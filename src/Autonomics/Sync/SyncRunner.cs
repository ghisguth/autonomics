using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Projections;
using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Storage;

using Microsoft.Extensions.Logging;

namespace Autonomics.Sync;

/// <summary>
/// The Garmin calls of one run (docs/architecture/GARMIN.md §4): activities, then the daily payloads newest day first, then the profiles. Every
/// write is its own statement, so a stop keeps what is stored. It never reads <see cref="StepResult.Outcome"/>: the failure is what decides.
/// </summary>
internal sealed class SyncRunner
{
	private const int PageSize = 100;
	private const string StartFormat = "yyyy-MM-dd HH:mm:ss";

	private readonly IGarminConnectSession _session;
	private readonly IGarminRawStore _raw;
	private readonly IActivityFitBlobStore _blobs;
	private readonly SyncWindow _window;
	private readonly bool _backfill;
	private readonly TimeSpan _delay;
	private readonly TimeProvider _time;
	private readonly SyncRunState _state;
	private readonly int _maxOutages;
	private readonly ILogger _logger;

	// The calls in a row that failed with a 5xx or a transport error, across all three phases; any other answer resets it.
	private int _outages;

	public SyncRunner(IGarminConnectSession session, IGarminRawStore raw, IActivityFitBlobStore blobs, SyncWindow window, bool backfill, TimeSpan delay, int maxOutages, TimeProvider time, SyncRunState state, ILogger logger)
	{
		_session = session;
		_raw = raw;
		_blobs = blobs;
		_window = window;
		_backfill = backfill;
		_delay = delay;
		_maxOutages = maxOutages;
		_time = time;
		_state = state;
		_logger = logger;
	}

	private enum PayloadShape
	{
		Content,
		Empty,
		Invalid,
	}

	/// <summary>Runs the three phases; it returns early when the session stopped.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when the run reached its end or stopped.</returns>
	public async Task RunAsync(CancellationToken cancellationToken)
	{
		try
		{
			await RunActivitiesAsync(cancellationToken).ConfigureAwait(false);
			if (_state.Stop is null)
			{
				await RunDailyAsync(cancellationToken).ConfigureAwait(false);
			}

			if (_state.Stop is null && !_backfill)
			{
				await RunProfilesAsync(cancellationToken).ConfigureAwait(false);
			}
		}
		finally
		{
			// The session is the counter: a stats_and_body day sends two requests and a forced refresh re-sends, so the runner cannot count sends per call.
			_state.Requests = _session.RequestsSent;
		}
	}

	private static ListedActivity Parse(GarminActivityMeta meta)
	{
		try
		{
			using var document = JsonDocument.Parse(meta.Json);
			if (document.RootElement.ValueKind == JsonValueKind.Object
				&& document.RootElement.TryGetProperty("startTimeLocal", out var text)
				&& text.ValueKind == JsonValueKind.String
				&& DateTime.TryParseExact(text.GetString(), StartFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
			{
				return new ListedActivity(meta, start);
			}
		}
		catch (JsonException)
		{
			// An unreadable summary has no start time; the caller records the failure.
		}

		return new ListedActivity(meta, null);
	}

	private static PayloadShape Classify(string text)
	{
		try
		{
			using var document = JsonDocument.Parse(text);
			var root = document.RootElement;
			var empty = (root.ValueKind == JsonValueKind.Object && !root.EnumerateObject().Any()) || (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() == 0);
			return empty ? PayloadShape.Empty : PayloadShape.Content;
		}
		catch (JsonException)
		{
			return PayloadShape.Invalid;
		}
	}

	private static bool IsOutage(GarminFetchFailure failure) => failure is GarminFetchFailure.ServerError or GarminFetchFailure.Transport;

	private async Task PaceAsync(CancellationToken cancellationToken)
	{
		if (_delay > TimeSpan.Zero)
		{
			await Task.Delay(_delay, _time, cancellationToken).ConfigureAwait(false);
		}
	}

	private SyncFailure Fail(string kind, string endpoint, DateOnly? day, StepResult? detail = null, Exception? error = null)
	{
		var failure = new SyncFailure(kind, endpoint, day, detail, error?.GetType().Name);
		_state.Failures.Add(failure);
		SyncLog.StepFailed(_logger, failure.Step, kind, detail?.Status ?? 0, detail?.Body.ToString() ?? "none", detail?.Result ?? "-", detail?.ElapsedMs ?? 0, failure.ErrorType ?? "-");
		return failure;
	}

	private void FailCall(GarminFetchFailure failure, string endpoint, DateOnly? day, StepResult? detail)
	{
		var own = Fail(failure.ToString(), endpoint, day, detail);
		_outages = IsOutage(failure) ? _outages + 1 : 0;
		StopFor(own, recorded: true);
	}

	// The stop decision shared by a failed call and a failed probe: a stop ends the run at the stopping failure, and a failure not yet recorded
	// (a probe's, whose failure lands in failed_steps only when it stops the run) is recorded before the stop it causes.
	private void StopFor(SyncFailure own, bool recorded)
	{
		if (_session.Stopped is { } stopped && RefreshStop.KindOf(stopped.Refresh) is { } kind)
		{
			// A refresh the 401 forced and Garmin rate-limited or blocked is that rate limit or block, not a lost authorization; like every other failure it lands in failed_steps, after the stopping call's own failure.
			if (!recorded)
			{
				_state.Failures.Add(own);
			}

			var refresh = new SyncFailure(kind, RefreshStop.Step, null, own.Detail, null);
			_state.Failures.Add(refresh);
			_state.Stop = refresh;
		}
		else if (_session.Stopped is not null || _outages >= _maxOutages)
		{
			if (!recorded)
			{
				_state.Failures.Add(own);
			}

			_state.Stop = own;
		}
	}

	private void Responded() => _outages = 0;

	private async Task RunActivitiesAsync(CancellationToken cancellationToken)
	{
		if (_backfill)
		{
			await RunBackfillActivitiesAsync(cancellationToken).ConfigureAwait(false);
			return;
		}

		var hasRows = await _raw.AnyActivityAsync(cancellationToken).ConfigureAwait(false);
		var fresh = new Dictionary<long, ListedActivity>();
		var known = new Dictionary<long, ListedActivity>();
		for (var start = 0; ; start += PageSize)
		{
			await PaceAsync(cancellationToken).ConfigureAwait(false);
			var step = $"activities page {start.ToString(CultureInfo.InvariantCulture)}";
			var result = await _session.GetActivitiesAsync(start, PageSize, cancellationToken).ConfigureAwait(false);
			if (result is GarminFetchFailed<IReadOnlyList<GarminActivityMeta>> failed)
			{
				// A partial listing has no certain oldest end: storing its newer half would hide the older half for good.
				_state.ActivitiesFailed++;
				FailCall(failed.Failure, step, null, failed.Step);
				return;
			}

			if (result is not GarminFetched<IReadOnlyList<GarminActivityMeta>> fetched)
			{
				break;
			}

			var page = fetched.Value;
			_state.Listed += page.Count;
			var knownIds = await _raw.GetKnownActivityIdsAsync([.. page.Select(m => m.ActivityId)], cancellationToken).ConfigureAwait(false);
			var cutOff = false;
			foreach (var listed in page.Select(Parse))
			{
				if (knownIds.Contains(listed.Meta.ActivityId))
				{
					known[listed.Meta.ActivityId] = listed;
				}
				else if (!hasRows && listed.Start is { } started && DateOnly.FromDateTime(started) < _window.From)
				{
					cutOff = true;
					break;
				}
				else
				{
					fresh[listed.Meta.ActivityId] = listed;
				}
			}

			if (cutOff || knownIds.Count > 0 || page.Count < PageSize)
			{
				break;
			}
		}

		await UpdateKnownAsync(known.Values, cancellationToken).ConfigureAwait(false);
		await StoreNewAsync(fresh.Values, cancellationToken).ConfigureAwait(false);
	}

	// A backfill lists from the newest page to the first activity before its window and takes the unknown ones inside it; newer and known ones are
	// the sync's. A failed page stops the run, so the next backfill plans the same window again.
	private async Task RunBackfillActivitiesAsync(CancellationToken cancellationToken)
	{
		var fresh = new Dictionary<long, ListedActivity>();
		for (var start = 0; ; start += PageSize)
		{
			await PaceAsync(cancellationToken).ConfigureAwait(false);
			var step = $"activities page {start.ToString(CultureInfo.InvariantCulture)}";
			var result = await _session.GetActivitiesAsync(start, PageSize, cancellationToken).ConfigureAwait(false);
			if (result is GarminFetchFailed<IReadOnlyList<GarminActivityMeta>> failed)
			{
				_state.ActivitiesFailed++;
				FailCall(failed.Failure, step, null, failed.Step);
				_state.Stop ??= _state.Failures[^1];
				return;
			}

			if (result is not GarminFetched<IReadOnlyList<GarminActivityMeta>> fetched)
			{
				break;
			}

			var page = fetched.Value;
			_state.Listed += page.Count;
			var knownIds = await _raw.GetKnownActivityIdsAsync([.. page.Select(m => m.ActivityId)], cancellationToken).ConfigureAwait(false);
			var older = false;
			foreach (var listed in page.Select(Parse))
			{
				if (listed.Start is not { } started)
				{
					continue;
				}

				var day = DateOnly.FromDateTime(started);
				if (day < _window.From)
				{
					older = true;
					break;
				}

				if (day <= _window.To && !knownIds.Contains(listed.Meta.ActivityId))
				{
					fresh[listed.Meta.ActivityId] = listed;
				}
			}

			if (older || page.Count < PageSize)
			{
				break;
			}
		}

		await StoreNewAsync(fresh.Values, cancellationToken).ConfigureAwait(false);
	}

	private async Task UpdateKnownAsync(IEnumerable<ListedActivity> known, CancellationToken cancellationToken)
	{
		foreach (var listed in known)
		{
			if (listed.Start is not { } start)
			{
				_state.ActivitiesFailed++;
				Fail("BadStartTime", $"activity {listed.Meta.ActivityId.ToString(CultureInfo.InvariantCulture)}", null);
				continue;
			}

			if (await _raw.UpdateActivityMetaAsync(listed.Meta.ActivityId, listed.Meta.Json, start, cancellationToken).ConfigureAwait(false) is { } previous)
			{
				_state.Updated++;
				_state.ActivityDays.Add(DateOnly.FromDateTime(previous));
				_state.ActivityDays.Add(DateOnly.FromDateTime(start));
			}
		}
	}

	// Oldest first, FIT blob before the raw row; the first failure halts the phase so a newer activity never sits above a gap.
	private async Task StoreNewAsync(IEnumerable<ListedActivity> fresh, CancellationToken cancellationToken)
	{
		foreach (var listed in fresh.OrderBy(a => a.Start ?? DateTime.MinValue).ThenBy(a => a.Meta.ActivityId))
		{
			var id = listed.Meta.ActivityId;
			var idText = id.ToString(CultureInfo.InvariantCulture);
			if (listed.Start is not { } start)
			{
				_state.ActivitiesFailed++;
				Fail("BadStartTime", $"activity {idText}", null);
				return;
			}

			var step = $"download {idText}";
			try
			{
				var sha = await _blobs.GetSha256Async(id, cancellationToken).ConfigureAwait(false);
				if (sha is null)
				{
					await PaceAsync(cancellationToken).ConfigureAwait(false);
					switch (await _session.DownloadOriginalAsync(id, cancellationToken).ConfigureAwait(false))
					{
						case GarminFetched<byte[]> file:
							sha = await _blobs.AddAsync(id, file.Value, cancellationToken).ConfigureAwait(false);
							break;
						case GarminNoData<byte[]>:
							_state.NoFile++;
							break;
						case GarminFetchFailed<byte[]> failed:
							_state.ActivitiesFailed++;
							FailCall(failed.Failure, step, null, failed.Step);
							if (_backfill && _state.Stop is null)
							{
								// A backfill never lists this window again, so one failed download does not hold back the rest.
								continue;
							}

							return;
						default:
							throw new InvalidOperationException("Unknown download result.");
					}
				}

				if (await _raw.InsertActivityAsync(id, listed.Meta.Json, sha, start, cancellationToken).ConfigureAwait(false))
				{
					_state.Added++;
					_state.ActivityDays.Add(DateOnly.FromDateTime(start));
				}
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				_state.ActivitiesFailed++;
				Fail("StoreFailed", step, null, error: ex);
				return;
			}
		}
	}

	private async Task RunDailyAsync(CancellationToken cancellationToken)
	{
		// The probe asks tomorrow's sleep before the window loop: when the watch already woke on that day (an eastward trip), the run fetches it first
		// so the day is stored and projected without waiting for a home-zone day to pass. The probe answer itself is never stored; a failed probe is
		// logged and counted under daily.sleep and counts toward the outage stop only.
		if (_window.Probe is { } probe)
		{
			await PaceAsync(cancellationToken).ConfigureAwait(false);
			switch (await _session.GetDailyAsync("sleep", probe, cancellationToken).ConfigureAwait(false))
			{
				case GarminFetched<string> fetched:
					Responded();
					if (SleepProbe.WokeOn(probe, fetched.Value, _time.GetUtcNow()))
					{
						await RunDayAsync(probe, cancellationToken).ConfigureAwait(false);
					}

					break;
				case GarminNoData<string>:
					Responded();
					break;
				case GarminFetchFailed<string> failed:
					// A failed probe is logged and counted under daily.sleep, never resets the outage count and lands in failed_steps only when it stops the run.
					_state.Daily("sleep").Failed++;
					var probeFailure = new SyncFailure(failed.Failure.ToString(), "sleep", probe, failed.Step, null);
					SyncLog.ProbeFailed(_logger, probeFailure.Step, probeFailure.Kind, failed.Step?.Status ?? 0);
					if (IsOutage(failed.Failure))
					{
						_outages++;
					}

					StopFor(probeFailure, recorded: false);
					break;
				default:
					throw new InvalidOperationException("Unknown probe result.");
			}

			if (_state.Stop is not null)
			{
				return;
			}
		}

		for (var day = _window.To; day >= _window.From; day = day.AddDays(-1))
		{
			await RunDayAsync(day, cancellationToken).ConfigureAwait(false);
			if (_state.Stop is not null)
			{
				return;
			}
		}
	}

	private async Task RunDayAsync(DateOnly day, CancellationToken cancellationToken)
	{
		foreach (var key in GarminDailyEndpoints.All)
		{
			await PaceAsync(cancellationToken).ConfigureAwait(false);
			var counts = _state.Daily(key);
			switch (await _session.GetDailyAsync(key, day, cancellationToken).ConfigureAwait(false))
			{
				case GarminFetched<string> fetched:
					Responded();
					switch (Classify(fetched.Value))
					{
						case PayloadShape.Empty:
							counts.Empty++;
							_state.CoveredDays.Add(day);
							break;
						case PayloadShape.Content:
							_state.CoveredDays.Add(day);
							if (await _raw.UpsertDailyAsync(day, key, fetched.Value, cancellationToken).ConfigureAwait(false))
							{
								counts.Stored++;
								_state.DailyDays.Add(day);
							}

							break;
						case PayloadShape.Invalid:
							counts.Failed++;
							Fail("Unparseable", key, day);
							break;
						default:
							throw new InvalidOperationException("Unknown payload shape.");
					}

					break;
				case GarminNoData<string>:
					Responded();
					counts.NoData++;
					_state.CoveredDays.Add(day);
					break;
				case GarminFetchFailed<string> failed:
					counts.Failed++;
					var transient = failed.Failure is GarminFetchFailure.ServerError or GarminFetchFailure.Transport;
					if (transient && DailyWellnessProjector.Endpoints.Contains(key))
					{
						_state.RetryDays.Add(day);
					}

					FailCall(failed.Failure, key, day, failed.Step);
					if (_state.Stop is not null)
					{
						return;
					}

					break;
				default:
					throw new InvalidOperationException("Unknown daily result.");
			}
		}
	}

	// A profile is a snapshot: an empty list is the truth (no gear), so it is stored too.
	private async Task RunProfilesAsync(CancellationToken cancellationToken)
	{
		foreach (var kind in GarminProfileKinds.All)
		{
			await PaceAsync(cancellationToken).ConfigureAwait(false);
			var step = $"profile {kind}";
			var counts = _state.Profile(kind);
			switch (await _session.GetProfileAsync(kind, cancellationToken).ConfigureAwait(false))
			{
				case GarminFetched<string> fetched when Classify(fetched.Value) != PayloadShape.Invalid:
					Responded();
					if (await _raw.UpsertProfileAsync(kind, fetched.Value, cancellationToken).ConfigureAwait(false))
					{
						counts.Stored++;
					}

					break;
				case GarminFetched<string>:
					Responded();
					counts.Failed++;
					Fail("Unparseable", step, null);
					break;
				case GarminNoData<string>:
					Responded();
					counts.NoData++;
					break;
				case GarminFetchFailed<string> failed:
					counts.Failed++;
					FailCall(failed.Failure, step, null, failed.Step);
					if (_state.Stop is not null)
					{
						return;
					}

					break;
				default:
					throw new InvalidOperationException("Unknown profile result.");
			}
		}
	}

	private sealed record ListedActivity(GarminActivityMeta Meta, DateTime? Start);
}
