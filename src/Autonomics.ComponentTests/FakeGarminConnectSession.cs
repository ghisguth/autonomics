using System.Globalization;

using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;

namespace Autonomics.ComponentTests;

/// <summary>
/// One run's scripted Connect calls. By default it serves the committed sample payloads (<c>resources/samples/garmin</c>) for
/// every day and records every call, also those a stopped session would refuse, so a test can prove no request follows a stop.
/// </summary>
internal sealed class FakeGarminConnectSession(FakeGarminConnectClient client) : IGarminConnectSession
{
	private const string SampleDay = "2026-12-06";

	private readonly Lock _lock = new();
	private readonly List<string> _requests = [];

	public GarminConnectStop? Stopped { get; set; }

	/// <summary>Gets the activity list the fake serves, newest first.</summary>
	public List<GarminActivityMeta> Activities { get; } = [];

	/// <summary>Gets or sets the answer of a daily call, or null for the sample payload.</summary>
	public Func<string, DateOnly, GarminFetch<string>?> Daily { get; set; } = (_, _) => null;

	/// <summary>Gets or sets the answer of an activity page call by its start offset, or null for the slice of <see cref="Activities"/>.</summary>
	public Func<int, GarminFetch<IReadOnlyList<GarminActivityMeta>>?> Page { get; set; } = _ => null;

	/// <summary>Gets or sets the answer of a profile call, or null for the sample payload.</summary>
	public Func<string, GarminFetch<string>?> Profile { get; set; } = _ => null;

	/// <summary>Gets or sets the answer of a download, or null for a sample zip.</summary>
	public Func<long, GarminFetch<byte[]>?> Download { get; set; } = _ => null;

	/// <summary>Gets or sets what happens when a request arrives (its text is the argument), for tests that hold or cancel a run.</summary>
	public Func<string, CancellationToken, Task>? BeforeRequest { get; set; }

	/// <summary>Gets or sets the answer of the forced refresh after a scripted 401: the stop carries it, as the real session's does. Null stops the session as a 401 that one refresh did not cure.</summary>
	public GarminAccess? RefreshOnUnauthorized { get; set; }

	public FakeGarminConnectClient Client { get; } = client;

	public IReadOnlyList<string> Requests
	{
		get
		{
			lock (_lock)
			{
				return [.. _requests];
			}
		}
	}

	/// <summary>Gets the number of recorded calls, the client's open record included: the fake has no HTTP layer to count.</summary>
	public int RequestsSent
	{
		get
		{
			lock (_lock)
			{
				return _requests.Count;
			}
		}
	}

	public void Record(string request)
	{
		lock (_lock)
		{
			_requests.Add(request);
		}
	}

	public async Task<GarminFetch<string>> GetDailyAsync(string endpoint, DateOnly day, CancellationToken cancellationToken)
	{
		await ArriveAsync($"daily {endpoint} {day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}", cancellationToken);
		return Daily(endpoint, day) is { } scripted ? Stop(scripted) : new GarminFetched<string>(GarminSamples.Text("metrics", endpoint, $"{SampleDay}.json"));
	}

	public async Task<GarminFetch<string>> GetProfileAsync(string kind, CancellationToken cancellationToken)
	{
		await ArriveAsync($"profile {kind}", cancellationToken);
		if (Profile(kind) is { } scripted)
		{
			return Stop(scripted);
		}

		return kind == GarminProfileKinds.Gear
			? new GarminFetched<string>("[]")
			: new GarminFetched<string>(GarminSamples.Text("metrics", kind + ".json"));
	}

	public async Task<GarminFetch<IReadOnlyList<GarminActivityMeta>>> GetActivitiesAsync(int start, int limit, CancellationToken cancellationToken)
	{
		await ArriveAsync($"activities {start.ToString(CultureInfo.InvariantCulture)}", cancellationToken);
		if (Page(start) is { } scripted)
		{
			return scripted;
		}

		IReadOnlyList<GarminActivityMeta> page = [.. Activities.Skip(start).Take(limit)];
		return new GarminFetched<IReadOnlyList<GarminActivityMeta>>(page);
	}

	public async Task<GarminFetch<byte[]>> DownloadOriginalAsync(long activityId, CancellationToken cancellationToken)
	{
		await ArriveAsync($"download {activityId.ToString(CultureInfo.InvariantCulture)}", cancellationToken);
		return Download(activityId) is { } scripted ? Stop(scripted) : new GarminFetched<byte[]>(GarminSamples.Bytes("90000000011.zip"));
	}

	private async Task ArriveAsync(string request, CancellationToken cancellationToken)
	{
		Record(request);
		if (BeforeRequest is { } before)
		{
			await before(request, cancellationToken);
		}
	}

	// A scripted 429, Cloudflare block, outage page or 401 stops the session, as the real one does.
	private T Stop<T>(T result)
		where T : class
	{
		if (result is GarminFetchFailed<string> { Failure: GarminFetchFailure.RateLimited or GarminFetchFailure.Blocked or GarminFetchFailure.Outage or GarminFetchFailure.Unauthorized } failed)
		{
			Stopped = new GarminConnectStop(failed.Failure, failed.Failure == GarminFetchFailure.Unauthorized ? RefreshOnUnauthorized : null);
		}
		else if (result is GarminFetchFailed<byte[]> { Failure: GarminFetchFailure.RateLimited or GarminFetchFailure.Blocked or GarminFetchFailure.Outage or GarminFetchFailure.Unauthorized } failedDownload)
		{
			Stopped = new GarminConnectStop(failedDownload.Failure, failedDownload.Failure == GarminFetchFailure.Unauthorized ? RefreshOnUnauthorized : null);
		}

		return result;
	}
}
