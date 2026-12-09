using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The sessions of one routine (the activity name, <c>Strength</c> when it has none) and its exercise by session max-weight matrix.</summary>
public sealed class StrengthRoutineDto
{
	/// <summary>Gets the routine name: the trimmed activity name, else <c>Strength</c>.</summary>
	public required string Routine { get; init; }

	/// <summary>Gets the sessions ordered by local start time, then activity id.</summary>
	public required IReadOnlyList<StrengthSessionDto> Sessions { get; init; }

	/// <summary>Gets the exercises sorted ordinally by name; each has one cell per session.</summary>
	public required IReadOnlyList<StrengthExerciseDto> Exercises { get; init; }
}
