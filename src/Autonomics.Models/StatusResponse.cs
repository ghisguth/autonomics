using System;

namespace Autonomics.Models;

/// <summary>The payload of <c>GET /api/status</c>: what is running, where, and whether its databases answer.</summary>
public sealed class StatusResponse
{
	/// <summary>Gets the application name.</summary>
	public required string Application { get; init; }

	/// <summary>Gets the informational version of the running build.</summary>
	public required string Version { get; init; }

	/// <summary>Gets the Git commit (40 lowercase hex) the running build was made from, <see langword="null"/> when it carries none.</summary>
	public string? Commit { get; init; }

	/// <summary>Gets the ASP.NET Core environment name (Development, Production).</summary>
	public required string Environment { get; init; }

	/// <summary>Gets the server time when the response was produced.</summary>
	public required DateTimeOffset ServerTimeUtc { get; init; }

	/// <summary>Gets the reachability of the main database (<c>autonomics</c>).</summary>
	public required DependencyStatus Database { get; init; }

	/// <summary>Gets the reachability of the blob database (<c>autonomics-blobs</c>).</summary>
	public required DependencyStatus BlobDatabase { get; init; }

	/// <summary>Gets the IANA id of the time zone days are counted in (<c>Calendar:TimeZone</c>), for example <c>America/Los_Angeles</c>.</summary>
	public required string TimeZone { get; init; }

	/// <summary>Gets the current day: today in <see cref="TimeZone"/>, or the next day once <c>garmin_daily_raw</c> holds a row dated it.</summary>
	public required DateOnly Today { get; init; }

	/// <summary>Gets the next tick of the garmin-sync CronJobs after <see cref="ServerTimeUtc"/>, computed in <see cref="TimeZone"/>. It says when a scheduled trigger is due, not whether that run will reach Garmin (a cool-down or a disconnected login records it skipped).</summary>
	public required DateTimeOffset NextScheduledSyncAt { get; init; }
}
