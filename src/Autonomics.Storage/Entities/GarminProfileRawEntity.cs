using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>garmin_profile_raw</c>: a profile-level Garmin payload that is not per day (DATA-MODEL.md §2).</summary>
public sealed class GarminProfileRawEntity
{
	/// <summary>Gets or sets the payload kind: <c>user_profile</c>, <c>devices</c>, <c>gear</c> or <c>personal_records</c>.</summary>
	public required string Kind { get; set; }

	/// <summary>Gets or sets the payload as JSON text; <c>jsonb</c> normalises key order and spacing.</summary>
	public required string Payload { get; set; }

	/// <summary>Gets or sets when the payload was last fetched (UTC, offset zero).</summary>
	public DateTimeOffset FetchedAt { get; set; }

	/// <summary>Gets or sets where the row came from: <c>archive</c> or <c>sync</c>.</summary>
	public required string Source { get; set; }
}
