using System;
using System.Diagnostics.CodeAnalysis;

namespace Autonomics.Analytics.Projections;

/// <summary>One projected row of <c>body_measurements</c>: a reading plus its key, its source upload and the projector version.</summary>
public sealed record BodyMeasurementRow : FitIndexReading
{
	/// <summary>Initializes a new instance of the <see cref="BodyMeasurementRow"/> class from a reading.</summary>
	/// <param name="reading">The reading whose values the row carries.</param>
	[SetsRequiredMembers]
	public BodyMeasurementRow(FitIndexReading reading)
		: base(reading)
	{
	}

	/// <summary>Gets the position among different readings of one kind that share a second: 0 unless there are several, then file order.</summary>
	public required int Seq { get; init; }

	/// <summary>Gets the date part of <see cref="FitIndexReading.MeasuredLocal"/>.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the id of the upload whose values the row carries.</summary>
	public required long UploadId { get; init; }

	/// <summary>Gets the version of the projector that produced the row.</summary>
	public required int ProjectorVersion { get; init; }
}
