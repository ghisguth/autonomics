using System;

namespace Autonomics.Storage.Entities;

/// <summary>A row of <c>fitindex_uploads</c>: one uploaded FitIndex CSV, verbatim (DATA-MODEL.md §2).</summary>
public sealed class FitIndexUploadEntity
{
	/// <summary>Gets or sets the upload id (<c>bigserial</c>).</summary>
	public long Id { get; set; }

	/// <summary>Gets or sets the file kind: <c>scale</c> or <c>tape</c>.</summary>
	public required string Kind { get; set; }

	/// <summary>Gets or sets the neutral name <c>&lt;kind&gt;-&lt;first 12 hex of sha256&gt;.csv</c>; the uploaded name carries a real name and is never stored (DATA-MODEL.md §2).</summary>
	public required string Filename { get; set; }

	/// <summary>Gets or sets the CSV text, verbatim including a leading UTF-8 BOM. Note for the seeder: <c>File.ReadAllText</c> strips the BOM, so read the bytes and decode without dropping it.</summary>
	public required string RawCsv { get; set; }

	/// <summary>Gets or sets the sha256 (lower-case hex) of the file bytes; unique, so re-uploading the same file is a no-op.</summary>
	public required string Sha256 { get; set; }

	/// <summary>Gets or sets when the file was uploaded (UTC, offset zero).</summary>
	public DateTimeOffset UploadedAt { get; set; }

	/// <summary>Gets or sets the earliest reading of <see cref="RawCsv"/> as written (local, no zone); a cache derived from the CSV, <see langword="null"/> until parsed or for a file with no readings.</summary>
	public DateTime? FirstReadingLocal { get; set; }

	/// <summary>Gets or sets the latest reading of <see cref="RawCsv"/> as written (local, no zone); a cache derived from the CSV, <see langword="null"/> until parsed or for a file with no readings.</summary>
	public DateTime? LastReadingLocal { get; set; }
}
