using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Connect;

/// <summary>One sync run's Connect calls. It is not thread-safe: one caller at a time (the sync holds the process-wide lock). Bodies come back verbatim.</summary>
public interface IGarminConnectSession
{
	/// <summary>Gets the reason this session stopped (429, Cloudflare or an unrecoverable 401), or null.</summary>
	GarminConnectStop? Stopped { get; }

	/// <summary>Gets the number of HTTP requests the session sent, the opening one included.</summary>
	int RequestsSent { get; }

	/// <summary>Fetches one daily payload.</summary>
	/// <param name="endpoint">A key of <see cref="GarminDailyEndpoints.All"/>.</param>
	/// <param name="day">The calendar day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The body text, no data or a failure.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The key is unknown.</exception>
	Task<GarminFetch<string>> GetDailyAsync(string endpoint, DateOnly day, CancellationToken cancellationToken);

	/// <summary>Fetches one profile payload.</summary>
	/// <param name="kind">A kind of <see cref="GarminProfileKinds.All"/>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The body text, no data or a failure.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The kind is unknown.</exception>
	Task<GarminFetch<string>> GetProfileAsync(string kind, CancellationToken cancellationToken);

	/// <summary>Fetches one page of the activity list, newest first.</summary>
	/// <param name="start">The offset, 0 or more.</param>
	/// <param name="limit">The page size, 1 to 1000.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The activities with their raw JSON, no data or a failure.</returns>
	/// <exception cref="ArgumentOutOfRangeException">The start or the limit is out of range.</exception>
	Task<GarminFetch<IReadOnlyList<GarminActivityMeta>>> GetActivitiesAsync(int start, int limit, CancellationToken cancellationToken);

	/// <summary>Downloads the original FIT zip of an activity.</summary>
	/// <param name="activityId">The activity id.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The zip bytes as Garmin sent them, no data when Garmin has no file, or a failure.</returns>
	Task<GarminFetch<byte[]>> DownloadOriginalAsync(long activityId, CancellationToken cancellationToken);
}
