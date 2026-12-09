namespace Autonomics.Models;

/// <summary>The result of <c>POST /api/fitindex/uploads</c>: the stored file and what the re-projection wrote.</summary>
public sealed class FitIndexUploadResponse
{
	/// <summary>Gets the id of the stored upload; the existing one when the same bytes were stored before.</summary>
	public long UploadId { get; init; }

	/// <summary>Gets the kind of the file, detected from its header.</summary>
	public FitIndexKind Kind { get; init; }

	/// <summary>Gets the neutral stored name <c>&lt;kind&gt;-&lt;first 12 hex of sha256&gt;.csv</c>; the uploaded name is never kept.</summary>
	public required string Filename { get; init; }

	/// <summary>Gets the lower-case hex sha256 of the file bytes.</summary>
	public required string Sha256 { get; init; }

	/// <summary>Gets a value indicating whether these exact bytes were already stored, so nothing was added.</summary>
	public bool AlreadyStored { get; init; }

	/// <summary>Gets the number of readings in the file after identical rows within it are collapsed.</summary>
	public int Readings { get; init; }

	/// <summary>Gets the number of <c>body_measurements</c> rows the re-projection wrote.</summary>
	public int BodyMeasurementRows { get; init; }
}
