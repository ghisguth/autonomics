namespace Autonomics.Models;

/// <summary>How one complete week did against the weekly template: quality runs, compliant long runs and strength, and the slots met of the slots the plan has (M4.59).</summary>
public sealed class WeeklyAdherenceDto
{
	/// <summary>Gets the quality runs (threshold or intervals) of the week.</summary>
	public required int QualityRuns { get; init; }

	/// <summary>Gets the planned quality runs per week; 0 switches the slot off.</summary>
	public required int PlannedQualityRuns { get; init; }

	/// <summary>Gets the long Z2 runs of the week, compliant and not.</summary>
	public required int LongRuns { get; init; }

	/// <summary>Gets the long Z2 runs within the planned-Z2 ceilings; a run over a ceiling counts in <see cref="LongRuns"/> only.</summary>
	public required int CompliantLongRuns { get; init; }

	/// <summary>Gets the planned compliant long runs per week; 0 switches the slot off.</summary>
	public required int PlannedLongRuns { get; init; }

	/// <summary>Gets the strength sessions of the week.</summary>
	public required int StrengthSessions { get; init; }

	/// <summary>Gets the minimum strength sessions per week that meets the template; 0 switches the slot off.</summary>
	public required int PlannedStrengthMin { get; init; }

	/// <summary>Gets the planned strength sessions per week.</summary>
	public required int PlannedStrengthSessions { get; init; }

	/// <summary>Gets how many of the active slots met their target.</summary>
	public required int SlotsMet { get; init; }

	/// <summary>Gets how many slots the plan has active (target above 0).</summary>
	public required int SlotsTotal { get; init; }
}
