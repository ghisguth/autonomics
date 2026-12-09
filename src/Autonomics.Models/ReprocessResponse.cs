using System;

namespace Autonomics.Models;

/// <summary>The result of <c>POST /api/reprocess</c>: the range that was asked for and, per projection, how many rows were written.</summary>
public sealed class ReprocessResponse
{
	/// <summary>Gets the requested first day, or <see langword="null"/> when the request had none.</summary>
	public DateOnly? From { get; init; }

	/// <summary>Gets the requested last day, or <see langword="null"/> when the request had none.</summary>
	public DateOnly? To { get; init; }

	/// <summary>Gets the <c>daily_wellness</c> rows written, or <see langword="null"/> when that projection did not run.</summary>
	public int? DailyWellnessRows { get; init; }

	/// <summary>Gets the <c>body_measurements</c> rows written, or <see langword="null"/> when that projection did not run.</summary>
	public int? BodyMeasurementRows { get; init; }

	/// <summary>Gets the <c>activities</c> rows written (their <c>strength_sets</c> are rebuilt with them), or <see langword="null"/> when that projection did not run.</summary>
	public int? ActivityRows { get; init; }
}
