using System;

namespace Autonomics.Models;

/// <summary>The most recent reading date of one kind (<c>GET /api/body/last</c>); <see langword="null"/> when the kind has no reading at all.</summary>
public sealed class BodyLastDto
{
	/// <summary>Gets the reading kind.</summary>
	public required FitIndexKind Kind { get; init; }

	/// <summary>Gets the date of the most recent reading of the kind, or <see langword="null"/> when it has none.</summary>
	public DateOnly? Date { get; init; }
}
