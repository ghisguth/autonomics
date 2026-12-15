namespace Autonomics.Models;

/// <summary>One heart rate zone of an activity detail: the profile's floor, the next floor minus one as the ceiling, and the stored minutes and share of the session.</summary>
public sealed class ActivityZoneDto
{
	/// <summary>Gets the zone number, 1 to 5.</summary>
	public required int Zone { get; init; }

	/// <summary>Gets the lower bound of the zone in beats per minute.</summary>
	public required int FloorBpm { get; init; }

	/// <summary>Gets the upper bound of the zone in beats per minute (the next floor minus one); <see langword="null"/> for zone 5, which is open-ended.</summary>
	public int? CeilingBpm { get; init; }

	/// <summary>Gets the minutes in the zone (zone seconds over 60, 1 decimal).</summary>
	public required decimal Minutes { get; init; }

	/// <summary>Gets the share of the five zone seconds in percent (1 decimal); <see langword="null"/> when the sum is 0.</summary>
	public decimal? Percent { get; init; }
}
