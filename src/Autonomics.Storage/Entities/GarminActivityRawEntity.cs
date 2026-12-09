using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>garmin_activity_raw</c>: the Garmin summary JSON of one activity (DATA-MODEL.md §2).</summary>
public sealed class GarminActivityRawEntity
{
	/// <summary>Gets or sets the Garmin activity id.</summary>
	public long ActivityId { get; set; }

	/// <summary>Gets or sets the activity summary as JSON text; <c>jsonb</c> normalises key order and spacing.</summary>
	public required string Meta { get; set; }

	/// <summary>Gets or sets the sha256 (lower-case hex) of the zip in the blob database's <c>activity_fit_blobs</c>; null when Garmin had no file. No foreign key: another database.</summary>
	public string? FitSha256 { get; set; }

	/// <summary>Gets or sets the local start time copied from <see cref="Meta"/> for indexing (<c>timestamp without time zone</c>, kind unspecified).</summary>
	public DateTime StartTimeLocal { get; set; }

	/// <summary>Gets or sets when the activity was last fetched (UTC, offset zero).</summary>
	public DateTimeOffset FetchedAt { get; set; }

	/// <summary>Gets or sets where the row came from: <c>archive</c> or <c>sync</c>.</summary>
	public required string Source { get; set; }
}
