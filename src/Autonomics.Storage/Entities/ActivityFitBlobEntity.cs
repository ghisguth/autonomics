using System;
using System.Diagnostics.CodeAnalysis;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>activity_fit_blobs</c> in the blob database: the ORIGINAL Garmin download of one activity.</summary>
public sealed class ActivityFitBlobEntity
{
	/// <summary>Gets or sets the Garmin activity id.</summary>
	public long ActivityId { get; set; }

	/// <summary>Gets or sets the sha256 (lower-case hex) of <see cref="ZipBytes"/>.</summary>
	public required string Sha256 { get; set; }

	/// <summary>Gets or sets the zip archive that holds the activity's <c>.fit</c> file.</summary>
	[SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "EF-mapped bytea column; byte[] is required for the Npgsql provider's binding.")]
	public required byte[] ZipBytes { get; set; }

	/// <summary>Gets or sets when the blob was stored.</summary>
	public DateTimeOffset CreatedAt { get; set; }

	/// <summary>Gets or sets where the zip came from: <c>archive</c>, <c>sync</c> or <c>mock</c>.</summary>
	public string Source { get; set; } = "archive";
}
