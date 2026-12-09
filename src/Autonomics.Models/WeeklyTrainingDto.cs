namespace Autonomics.Models;

/// <summary>The activity aggregates of a week; an absent activity counts as 0, not as missing data.</summary>
public sealed class WeeklyTrainingDto
{
	/// <summary>Gets the number of runs.</summary>
	public required int RunSessions { get; init; }

	/// <summary>Gets the run distance in kilometres (2 decimals).</summary>
	public required decimal RunDistanceKm { get; init; }

	/// <summary>Gets the run time in whole seconds (moving time, else elapsed time).</summary>
	public required decimal RunTimeS { get; init; }

	/// <summary>Gets the number of strength sessions.</summary>
	public required int StrengthSessions { get; init; }

	/// <summary>Gets the number of swims.</summary>
	public required int SwimSessions { get; init; }

	/// <summary>Gets the swim distance in whole metres.</summary>
	public required decimal SwimDistanceM { get; init; }

	/// <summary>Gets the training load over all activities of the week (1 decimal).</summary>
	public required decimal TotalLoad { get; init; }
}
