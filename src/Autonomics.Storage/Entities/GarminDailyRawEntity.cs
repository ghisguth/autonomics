using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>garmin_daily_raw</c>: one Garmin daily endpoint response for one local day (DATA-MODEL.md §2).</summary>
public sealed class GarminDailyRawEntity
{
	/// <summary>Gets or sets the local calendar day (primary key part).</summary>
	public DateOnly Date { get; set; }

	/// <summary>Gets or sets the endpoint key, one of the 20 daily endpoints of GARMIN.md (primary key part).</summary>
	public required string Endpoint { get; set; }

	/// <summary>Gets or sets the response body as JSON text; <c>jsonb</c> normalises key order and spacing, so the original bytes are not reproducible.</summary>
	public required string Payload { get; set; }

	/// <summary>Gets or sets when the payload was last fetched (UTC, offset zero).</summary>
	public DateTimeOffset FetchedAt { get; set; }

	/// <summary>Gets or sets where the row came from: <c>archive</c> or <c>sync</c>.</summary>
	public required string Source { get; set; }
}
