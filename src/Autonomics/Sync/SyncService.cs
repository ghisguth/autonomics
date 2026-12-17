using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Models;
using Autonomics.Projections;
using Autonomics.ReadModels;
using Autonomics.Storage;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Autonomics.Sync;

/// <summary>
/// The Garmin sync (docs/architecture/GARMIN.md §4). One run at a time per process: a second start returns the running run. The run is a task the
/// service owns, ended only by the application stopping, never by the request that started it.
/// </summary>
internal sealed class SyncService : ISyncService, IDisposable
{
	/// <summary>How long a trigger after a rate limit or a block is skipped (docs/architecture/GARMIN.md §2).</summary>
	public static readonly TimeSpan CoolDown = TimeSpan.FromMinutes(30);

	private readonly IGarminConnectClient _client;
	private readonly IGarminSession _session;
	private readonly ISyncRunStore _runs;
	private readonly IGarminRawStore _raw;
	private readonly IActivityFitBlobStore _blobs;
	private readonly ReprocessService _reprocess;
	private readonly TimeProvider _time;
	private readonly LocalCalendar _calendar;
	private readonly IOptions<SyncOptions> _options;
	private readonly IHostApplicationLifetime _lifetime;
	private readonly ILogger<SyncService> _logger;

	// _start serializes the prelude of StartAsync; _gate is held by a run from its start row to its end row, and a backfill job releases it across its pause.
	private readonly SemaphoreSlim _start = new(1, 1);
	private readonly SemaphoreSlim _gate = new(1, 1);

	// The job's stage signals: every chunk start and every pause entry is counted, and a waiter of WaitForBackfillAsync completes when both counts it asks for have passed.
	private readonly Lock _signals = new();
	private readonly List<TaskCompletionSource> _signalWaiters = [];
	private SyncRunDto? _running;

	// The live backfill job flag, set before Task.Run and cleared only in the job's finally: while it lives, running or paused, a second backfill answers 409 with the newest run, and a job that ends at once is never left behind as live.
	private bool _backfillLive;

	// The backfill job's newest run — never a scheduled sync's — which a second backfill's 409 carries while the job lives: the running chunk during a chunk, the newest finished run in a pause.
	private SyncRunDto? _backfillNewest;

	// The stage counts the job's signals rise, which WaitForBackfillAsync waits for.
	private int _chunksStarted;
	private int _pausesEntered;

	public SyncService(
		IGarminConnectClient client,
		IGarminSession session,
		ISyncRunStore runs,
		IGarminRawStore raw,
		IActivityFitBlobStore blobs,
		ReprocessService reprocess,
		TimeProvider time,
		LocalCalendar calendar,
		IOptions<SyncOptions> options,
		IHostApplicationLifetime lifetime,
		ILogger<SyncService> logger)
	{
		_client = client;
		_session = session;
		_runs = runs;
		_raw = raw;
		_blobs = blobs;
		_reprocess = reprocess;
		_time = time;
		_calendar = calendar;
		_options = options;
		_lifetime = lifetime;
		_logger = logger;
	}

	/// <summary>Gets the task of the newest run, or <see langword="null"/> before the first. <see cref="SyncShutdownService"/> awaits it so the host keeps its services until the run has recorded its end.</summary>
	public Task? CurrentRun { get; private set; }

	/// <summary>Gets the backfill job's task, assigned right after Task.Run and read only by <see cref="SyncShutdownService"/>, which awaits a finished task harmlessly; <see langword="null"/> when the process has none — a chunk that starts after a sync ran during the pause records its end before the host disposes its services.</summary>
	internal Task? BackfillJob { get; private set; }

	public Task<SyncStart> StartAsync(SyncTrigger trigger, CancellationToken cancellationToken) =>
		trigger == SyncTrigger.Backfill ? throw new ArgumentException("A backfill starts through StartBackfillAsync.", nameof(trigger)) : StartCoreAsync(trigger, null, cancellationToken);

	public Task<SyncStart> StartBackfillAsync(DateOnly from, CancellationToken cancellationToken) => StartCoreAsync(SyncTrigger.Backfill, from, cancellationToken);

	public void Dispose()
	{
		_start.Dispose();
		_gate.Dispose();
	}

	/// <summary>Waits until the job has started at least <paramref name="chunkStarts"/> chunks and entered its pause at least <paramref name="pauses"/> times, so a caller never races the job between two of its stages.</summary>
	internal async Task WaitForBackfillAsync(int chunkStarts, int pauses, CancellationToken cancellationToken)
	{
		while (true)
		{
			cancellationToken.ThrowIfCancellationRequested();
			TaskCompletionSource waiter;
			lock (_signals)
			{
				if (_chunksStarted >= chunkStarts && _pausesEntered >= pauses)
				{
					return;
				}

				waiter = new(TaskCreationOptions.RunContinuationsAsynchronously);
				_signalWaiters.Add(waiter);
			}

			using (cancellationToken.Register(static state => ((TaskCompletionSource)state!).TrySetResult(), waiter))
			{
				await waiter.Task.ConfigureAwait(false);
			}

			lock (_signals)
			{
				_signalWaiters.Remove(waiter);
			}
		}
	}

	private static SyncRunFinish Finish(SyncRunState state, Outcome outcome, SyncWindow window, SyncSuccess? lastSuccess, bool backfill, bool retry)
	{
		var counts = state.ToCountsJson();
		var failedSteps = state.ToFailedStepsJson();
		var failures = state.Failures.Count;
		if (outcome.Skipped is { } authStatus)
		{
			return new SyncRunFinish(SyncRunStatus.Skipped, authStatus, 0, 0, failures, counts, null, FailedStepsJson: failedSteps);
		}

		if (outcome.Failed)
		{
			return new SyncRunFinish(SyncRunStatus.Failed, null, state.DailyStored, state.Added, failures, counts, outcome.Error, FailedStepsJson: failedSteps);
		}

		if (failures > 0)
		{
			var first = state.Failures[0];
			var error = string.Create(CultureInfo.InvariantCulture, $"{failures} failures; first: {first.Kind} at {first.Step}");

			// A retry row records no resume of its own: its absence is the once-only marker, across processes.
			var resumeFrom = backfill ? retry ? null : BackfillResumeFrom(state, window) : ResumeFrom(state, window, lastSuccess);
			return new SyncRunFinish(SyncRunStatus.Partial, null, state.DailyStored, state.Added, failures, counts, error, resumeFrom, FailedStepsJson: failedSteps);
		}

		return new SyncRunFinish(SyncRunStatus.Succeeded, null, state.DailyStored, state.Added, 0, counts, null, FailedStepsJson: failedSteps);
	}

	// The oldest planned day the next full window starts from (docs/architecture/GARMIN.md section 4): a day with no successful daily call, or a day the
	// next day's 7-day minimum leaves out where a projected endpoint failed with a 5xx or a transport error, unless the last success already resumed for
	// it (one retry, then the day is given up). Only a partial run can have one: a succeeded run had no failed call.
	private static DateOnly? ResumeFrom(SyncRunState state, SyncWindow window, SyncSuccess? lastSuccess)
	{
		var leftOut = SyncWindow.LeftOut(window.To);
		DateOnly? lastLeftOut = lastSuccess is null ? null : SyncWindow.LeftOut(lastSuccess.WindowTo);
		for (var day = window.From; day <= window.To; day = day.AddDays(1))
		{
			var retried = lastSuccess is { ResumeFrom: { } resumedFrom } && day >= resumedFrom && lastLeftOut is { } lastOut && day <= lastOut;
			if (!state.CoveredDays.Contains(day) || (state.RetryDays.Contains(day) && day <= leftOut && !retried))
			{
				return day;
			}
		}

		return null;
	}

	// The oldest day of a partial backfill chunk the job fetches again (docs/architecture/GARMIN.md section 4, Backfill): one where an endpoint the
	// projections read failed with a 5xx or a transport error. No 7-day bound and no last-success guard: no later window re-covers a backfill day, and
	// the job retries a chunk at most once, so a day that fails again is given up.
	private static DateOnly? BackfillResumeFrom(SyncRunState state, SyncWindow window)
	{
		for (var day = window.From; day <= window.To; day = day.AddDays(1))
		{
			if (state.RetryDays.Contains(day))
			{
				return day;
			}
		}

		return null;
	}

	// A backfill job walks on only while a chunk ended succeeded or partial and stored something; a failed or skipped run, a run that stored nothing,
	// a reached from and the application stopping all end it, and a restart leaves the same command to resume from the stored frontier.
	private static bool CanChain(SyncRunDto finished) =>
		(finished.Status == SyncRunStatus.Succeeded || finished.Status == SyncRunStatus.Partial) && (finished.DailyUpserts > 0 || finished.ActivitiesAdded > 0);

	private async Task<SyncStart> StartCoreAsync(SyncTrigger trigger, DateOnly? backfillFrom, CancellationToken cancellationToken)
	{
		await _start.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			// A backfill job answers its own second request for its whole life, the pause included, with its newest run: the flag guards it, and a scheduled sync's run during the pause never replaces it.
			if (trigger == SyncTrigger.Backfill && _backfillLive)
			{
				return new SyncAlreadyRunning(_backfillNewest ?? throw new InvalidOperationException("A live backfill job without a run."));
			}

			// A run holds the gate from before its row exists until after its last write, and _running is set before _start is released.
			if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
			{
				return new SyncAlreadyRunning(_running ?? throw new InvalidOperationException("A held gate without a running run."));
			}

			var handedOver = false;
			try
			{
				var prelude = await PrepareAsync(trigger, backfillFrom, null, cancellationToken).ConfigureAwait(false);
				if (prelude.Refused is { } reason)
				{
					return new SyncBackfillRefused(reason);
				}

				if (prelude.Skipped is { } skipped)
				{
					return new SyncSkipped(skipped);
				}

				var running = prelude.Running!;
				_running = running;
				var stopping = _lifetime.ApplicationStopping;
				if (trigger == SyncTrigger.Backfill)
				{
					// The flag and the newest run are set before the task starts, so a job whose body ends at once is never left behind as live, answering 409 to every later backfill.
					_backfillLive = true;
					_backfillNewest = running;
				}

				var completion = Task.Run(() => RunGatedAsync(running, trigger, backfillFrom, prelude.Window, prelude.LastSuccess, prelude.Retry, stopping), CancellationToken.None);
				CurrentRun = completion;
				if (trigger == SyncTrigger.Backfill)
				{
					BackfillJob = completion;
				}

				handedOver = true;
				return new SyncStarted(running, completion);
			}
			finally
			{
				if (!handedOver)
				{
					_gate.Release();
				}
			}
		}
		finally
		{
			_start.Release();
		}
	}

	private async Task<Prelude> PrepareAsync(SyncTrigger trigger, DateOnly? backfillFrom, SyncWindow? chunk, CancellationToken cancellationToken, Func<SyncRunDto, Task>? claim = null)
	{
		// A row still "running" while this process holds the gate belongs to a process that is gone.
		await _runs.AbandonRunningAsync(cancellationToken).ConfigureAwait(false);
		var today = _calendar.Today(_time);
		var retry = false;
		if (chunk is null && backfillFrom is { } from)
		{
			var plan = await PlanChunkAsync(today, from, cancellationToken).ConfigureAwait(false);
			if (plan.Refused is { } reason)
			{
				return new Prelude(null, null, default, null, reason);
			}

			chunk = plan.Chunk;
			retry = plan.Retry;
		}

		if (await _runs.GetLastStopAsync(cancellationToken).ConfigureAwait(false) is { } stop && _time.GetUtcNow() - stop < CoolDown)
		{
			return new Prelude(await _runs.AddSkippedRunAsync(trigger, null, "CoolingDown", cancellationToken).ConfigureAwait(false), null, default, null);
		}

		var state = await _session.GetStateAsync(cancellationToken).ConfigureAwait(false);
		if (state.Status != GarminAuthStatus.Connected)
		{
			return new Prelude(await _runs.AddSkippedRunAsync(trigger, state.Status.ToString(), null, cancellationToken).ConfigureAwait(false), null, default, null);
		}

		SyncSuccess? lastSuccess = null;
		SyncWindow window;
		if (chunk is { } backfill)
		{
			window = backfill;
		}
		else
		{
			lastSuccess = await _runs.GetLastSuccessAsync(cancellationToken).ConfigureAwait(false);
			var newestDay = await _raw.GetNewestDailyDateAsync(cancellationToken).ConfigureAwait(false);
			window = SyncWindow.Plan(today, _calendar, lastSuccess, newestDay);
		}

		var running = await _runs.StartRunAsync(trigger, window.From, window.To, GarminAuthStatus.Connected.ToString(), cancellationToken).ConfigureAwait(false);
		if (claim is not null)
		{
			// The chain claims the row where the prelude inserts it, so a 409 issued while the chunk is being prepared names the running chunk, as API.md promises.
			await claim(running).ConfigureAwait(false);
		}

		return new Prelude(null, running, window, lastSuccess, Retry: retry);
	}

	// The backfill plan without writing anything: the chunk the next fetch takes, or the reason there is none. The job's
	// decision before its pause and PrepareAsync share it.
	private async Task<ChunkPlan> PlanChunkAsync(DateOnly today, DateOnly from, CancellationToken cancellationToken)
	{
		var earliest = BackfillWindow.Earliest(today);
		if (from < earliest)
		{
			return new ChunkPlan(null, string.Create(CultureInfo.InvariantCulture, $"A backfill reaches back at most {BackfillWindow.MaxYears} years, to {SyncDayFormat.Format(earliest)}."));
		}

		var oldestRaw = await _raw.GetOldestDailyDateAsync(cancellationToken).ConfigureAwait(false);
		var progress = await _runs.GetBackfillProgressAsync(cancellationToken).ConfigureAwait(false);

		// The durable retry: a partial chunk's resume range the next plan fetches before the walk-on, across a skip, a stop and a restart.
		if (progress.PendingRetry is { } pending)
		{
			return new ChunkPlan(new SyncWindow(pending.ResumeFrom, pending.WindowTo, Full: true), null, Retry: true);
		}

		var frontier = BackfillWindow.Frontier(today, oldestRaw, progress);
		var chunk = BackfillWindow.Plan(from, frontier);
		return chunk is null
			? new ChunkPlan(null, $"Nothing older to fetch: the history already reaches {SyncDayFormat.Format(frontier)}.")
			: new ChunkPlan(chunk, null);
	}

	private async Task<SyncRunDto> RunGatedAsync(SyncRunDto running, SyncTrigger trigger, DateOnly? backfillFrom, SyncWindow window, SyncSuccess? lastSuccess, bool retry, CancellationToken stopping)
	{
		// The chain releases the gate across its pause and reports whether it still holds it; the finally releases only when held, never a gate a pause-time run has taken. A throw can only happen with the gate held: the one released window, the pause, cannot throw.
		var gateHeld = true;
		try
		{
			var (finished, held) = trigger == SyncTrigger.Backfill
				? await RunBackfillJobAsync(running, backfillFrom, window, lastSuccess, retry, stopping).ConfigureAwait(false)
				: (await RunAsync(running, trigger, window, lastSuccess, stopping).ConfigureAwait(false), true);
			gateHeld = held;
			return finished;
		}
		finally
		{
			if (trigger == SyncTrigger.Backfill)
			{
				_backfillLive = false;
			}

			if (gateHeld)
			{
				_gate.Release();
			}
		}
	}

	// The chain behind a backfill's first chunk (docs/architecture/GARMIN.md section 4, Backfill): it walks on while a chunk stored something and the application is not stopping, and reports whether the gate is still held — a stop at the pause ends the job with the gate left released for the pause's run.
	private async Task<(SyncRunDto Finished, bool GateHeld)> RunBackfillJobAsync(SyncRunDto running, DateOnly? backfillFrom, SyncWindow window, SyncSuccess? lastSuccess, bool retry, CancellationToken stopping)
	{
		var gateHeld = true;
		SignalChunkStarted();
		var finished = await RunAsync(running, SyncTrigger.Backfill, window, lastSuccess, stopping, retry).ConfigureAwait(false);

		// A second backfill answers 409 with the job's newest run for the whole job, the pause included.
		await MarkChainAsync(finished).ConfigureAwait(false);
		SyncWindow? planned = null;
		try
		{
			while (backfillFrom is { } from && CanChain(finished) && !stopping.IsCancellationRequested)
			{
				// The next chunk — a partial chunk's stored retry [resume day, its window_to] first, else the walk-on — is planned before the pause
				// and held across it; the plan writes nothing, and a refused plan ends the chain. A retry row records no resume of its own, so a
				// retry chunk that fails again is given up and the walk-on plans the next chunk as today.
				planned = null;
				var plan = await PlanChunkAsync(_calendar.Today(_time), from, stopping).ConfigureAwait(false);
				if (plan.Refused is not null)
				{
					break;
				}

				var next = plan.Chunk;
				planned = next;

				// The gate is released across the pause so a scheduled or manual sync runs during it; the pause is the one time the job holds no row.
				_gate.Release();
				gateHeld = false;
				if (!await PauseAsync(stopping).ConfigureAwait(false))
				{
					// The application stopped during the pause: the job ends at the pause, before it takes the gate back.
					break;
				}

				await _gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
				gateHeld = true;

				// The chunk was planned before the pause and is held across it; the cool-down and session checks still follow the pause, so a stop or an expired session recorded during the pause skips it with no request sent.
				var prelude = await PrepareAsync(SyncTrigger.Backfill, from, next, stopping, MarkChainAsync).ConfigureAwait(false);
				if (prelude.Refused is not null)
				{
					break;
				}

				if (prelude.Skipped is { } skipped)
				{
					finished = skipped;
					break;
				}

				SignalChunkStarted();
				finished = await RunAsync(prelude.Running!, SyncTrigger.Backfill, prelude.Window, prelude.LastSuccess, stopping, plan.Retry).ConfigureAwait(false);
				await MarkChainAsync(finished).ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException) when (stopping.IsCancellationRequested)
		{
			// The application stopped between two chunks: planning or preparing ended with the stop, the job's last row and the gate stand as they are, and the job ends as stopped, never as an unobserved fault.
		}
		catch (Exception ex)
		{
			// Any other fault of the chain is logged with its chunk before it faults the job task, so the fault is never unobserved and unlogged.
			_logger.LogError(ex, "Backfill job faulted from {From} at chunk {Chunk}.", backfillFrom is { } faultFrom ? SyncDayFormat.Format(faultFrom) : "none", planned is { } chunk ? $"{SyncDayFormat.Format(chunk.From)} to {SyncDayFormat.Format(chunk.To)}" : "none");
			throw;
		}

		return (finished, gateHeld);
	}

	// The job publishes its stage so a caller can wait for it: the counts rise under the signal lock and every waiter wakes to re-check its counts.
	private void SignalChunkStarted() => SignalBackfill(1, 0);

	private void SignalPauseEntered() => SignalBackfill(0, 1);

	private void SignalBackfill(int chunks, int pauses)
	{
		TaskCompletionSource[] waiters;
		lock (_signals)
		{
			_chunksStarted += chunks;
			_pausesEntered += pauses;
			waiters = [.. _signalWaiters];
		}

		foreach (var waiter in waiters)
		{
			waiter.TrySetResult();
		}
	}

	// The chain's claim of its newest run, called by PrepareAsync right after the prelude inserts the chunk's row; the write takes _start, the lock StartCoreAsync reads the newest under for its already-running answers. StartCoreAsync never blocks on the gate while holding _start, so this cannot deadlock.
	private async Task MarkChainAsync(SyncRunDto run)
	{
		await _start.WaitAsync().ConfigureAwait(false);
		try
		{
			_running = run;
			_backfillNewest = run;
		}
		finally
		{
			_start.Release();
		}
	}

	// The pause between two chunks waits on the TimeProvider and returns false when the application stops, so the chain breaks before it takes the gate back and the job ends at the pause with the last chunk's row; the job flag answers a second backfill across it, the gate released for the pause.
	private async Task<bool> PauseAsync(CancellationToken stopping)
	{
		var pause = _options.Value.BackfillPause;
		try
		{
			if (pause > TimeSpan.Zero)
			{
				// The timer is registered before the signal: a clock advance right after the signal fires a timer that already exists, so the signal never precedes the pause it proves.
				var waiting = Task.Delay(pause, _time, stopping);
				SignalPauseEntered();
				await waiting.ConfigureAwait(false);
			}
		}
		catch (OperationCanceledException)
		{
			// The application is stopping: the pause ends with it and the job stops too.
		}

		return !stopping.IsCancellationRequested;
	}

	private async Task<SyncRunDto> RunAsync(SyncRunDto running, SyncTrigger trigger, SyncWindow window, SyncSuccess? lastSuccess, CancellationToken stopping, bool retry = false)
	{
		var state = new SyncRunState();
		var outcome = new Outcome();
		var backfill = trigger == SyncTrigger.Backfill;
		try
		{
			await ExecuteAsync(window, backfill, state, outcome, stopping).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			outcome.Fail("Cancelled");
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			outcome.Fail(ex.GetType().Name);
		}

		// What was stored is projected whatever ended the run, shutdown included: a stored activity nobody projects stays hidden until a manual reprocess.
		var projected = await ProjectAsync(state).ConfigureAwait(false);
		if (!projected && !outcome.Failed && outcome.Skipped is null)
		{
			outcome.Fail("ProjectionFailed");
		}

		var finish = Finish(state, outcome, window, lastSuccess, backfill, retry);
		SyncRunDto finished;
		try
		{
			finished = await _runs.FinishRunAsync(running.Id, finish, CancellationToken.None).ConfigureAwait(false);
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			SyncLog.FinishFailed(_logger, running.Id, ex.GetType().Name);
			throw;
		}

		SyncLog.RunFinished(_logger, finished.Id, trigger, finished.Status, SyncDayFormat.Format(window.From), SyncDayFormat.Format(window.To), finish.CountsJson);
		return finished;
	}

	private async Task ExecuteAsync(SyncWindow window, bool backfill, SyncRunState state, Outcome outcome, CancellationToken stopping)
	{
		var open = await _client.OpenAsync(stopping).ConfigureAwait(false);
		switch (open)
		{
			case GarminConnectDenied denied:
				outcome.Skip(denied.Status.ToString());
				break;
			case GarminConnectUnavailable unavailable:
				outcome.Fail(RefreshStop.KindOf(unavailable.Reason) is { } kind ? $"{kind} at {RefreshStop.Step}" : "Unavailable");
				break;
			case GarminConnectFailed failed:
				// Only the failure decides: the step's own outcome field is not trusted; the count is the session's own.
				state.Requests = failed.RequestsSent;

				// A refresh the opening 401 forced and Garmin rate-limited or blocked is that rate limit or block, as it is mid-run.
				var failure = RefreshStop.KindOf(failed.Refresh) is { } refreshKind ? new SyncFailure(refreshKind, RefreshStop.Step, null, failed.Step, null) : new SyncFailure(failed.Failure.ToString(), "open", null, failed.Step, null);
				state.Failures.Add(failure);
				SyncLog.StepFailed(_logger, failure.Step, failure.Kind, failed.Step?.Status ?? 0, failed.Step?.Body.ToString() ?? "none", failed.Step?.Result ?? "-", failed.Step?.ElapsedMs ?? 0, "-");
				outcome.Fail($"{failure.Kind} at {failure.Step}");
				break;
			case GarminConnectOpened opened:
				var runner = new SyncRunner(opened.Session, _raw, _blobs, window, backfill, _options.Value.RequestDelay, _options.Value.MaxConsecutiveOutages, _time, state, _logger);
				await runner.RunAsync(stopping).ConfigureAwait(false);
				if (state.Stop is { } stop)
				{
					outcome.Fail($"{stop.Kind} at {stop.Step}");
				}

				break;
			default:
				throw new InvalidOperationException("Unknown open result.");
		}
	}

	// The ranges are a few days, so this takes well under a second even after the stopping token fired: it uses no token.
	private async Task<bool> ProjectAsync(SyncRunState state)
	{
		var ok = true;
		if (state.DailyDays is { Min: { } from, Max: { } to })
		{
			ok &= await TryProjectAsync(new ReprocessRequest { From = from, To = to, Scope = ReprocessScope.Daily }).ConfigureAwait(false);
		}

		if (state.ActivityDays is { Min: { } activityFrom, Max: { } activityTo })
		{
			ok &= await TryProjectAsync(new ReprocessRequest { From = activityFrom, To = activityTo, Scope = ReprocessScope.Activities }).ConfigureAwait(false);
		}

		return ok;
	}

	private async Task<bool> TryProjectAsync(ReprocessRequest request)
	{
		try
		{
			await _reprocess.RunAsync(request, CancellationToken.None).ConfigureAwait(false);
			return true;
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			SyncLog.ProjectionFailed(_logger, request.Scope.ToString()!, ex.GetType().Name);
			return false;
		}
	}

	private readonly record struct Prelude(SyncRunDto? Skipped, SyncRunDto? Running, SyncWindow Window, SyncSuccess? LastSuccess, string? Refused = null, bool Retry = false);

	private readonly record struct ChunkPlan(SyncWindow? Chunk, string? Refused, bool Retry = false);

	private sealed class Outcome
	{
		public bool Failed { get; private set; }

		public string? Error { get; private set; }

		public string? Skipped { get; private set; }

		// The first reason stays: a later projection failure never replaces the cause.
		public void Fail(string error)
		{
			if (!Failed)
			{
				Failed = true;
				Error = error;
			}
		}

		public void Skip(string authStatus) => Skipped = authStatus;
	}
}
