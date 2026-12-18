using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>One exercise of a routine: its max weight in every session and the change from the first to the last third, outliers left out.</summary>
public sealed class StrengthExerciseDto
{
	/// <summary>Gets the normalised exercise name.</summary>
	public required string Exercise { get; init; }

	/// <summary>Gets one cell per session of the routine, in the order of <see cref="StrengthRoutineDto.Sessions"/>.</summary>
	public required IReadOnlyList<StrengthCellDto> Cells { get; init; }

	/// <summary>Gets the median max weight of the first third of the clean weighted cells (1 decimal); <see langword="null"/> with fewer than two.</summary>
	public decimal? FirstThirdKg { get; init; }

	/// <summary>Gets the median max weight of the last third of the clean weighted cells (1 decimal); <see langword="null"/> with fewer than two.</summary>
	public decimal? LastThirdKg { get; init; }

	/// <summary>Gets the last third minus the first third (1 decimal, rounded from the unrounded difference); <see langword="null"/> with fewer than two clean weighted cells.</summary>
	public decimal? DeltaKg { get; init; }

	/// <summary>Gets the double-progression verdict of the latest session's FIT sets, or <see langword="null"/> when the exercise is unconfigured, has no FIT sets or no working sets.</summary>
	public StrengthAdviceDto? Advice { get; init; }
}
