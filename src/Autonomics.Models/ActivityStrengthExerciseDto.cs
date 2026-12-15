using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>One exercise of a strength session detail: its name and its working sets in file order.</summary>
public sealed class ActivityStrengthExerciseDto
{
	/// <summary>Gets the exercise name in words.</summary>
	public required string Exercise { get; init; }

	/// <summary>Gets the working sets, numbered from 1 in file order, with the top set marked.</summary>
	public required IReadOnlyList<ActivityStrengthSetDto> Sets { get; init; }
}
