using System;
using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>One activity of <c>activities</c> (<c>GET /api/activities</c>). A value the sources do not support is <see langword="null"/>, never 0. The activity name and the location are never returned.</summary>
public sealed class ActivityDto
{
	/// <summary>Gets the Garmin activity id.</summary>
	public required long ActivityId { get; init; }

	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the local start time as stored, no offset.</summary>
	public required DateTime StartTimeLocal { get; init; }

	/// <summary>Gets the coarse kind.</summary>
	public required ActivityKind Kind { get; init; }

	/// <summary>Gets the Garmin type key.</summary>
	public string? TypeKey { get; init; }

	/// <summary>Gets the stored workout type (wire name, for example <c>longZ2</c>); <see langword="null"/> unless the activity is a run.</summary>
	public string? WorkoutType { get; init; }

	/// <summary>Gets the distance in whole metres.</summary>
	public decimal? DistanceM { get; init; }

	/// <summary>Gets the timer duration in whole seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the moving time in whole seconds.</summary>
	public decimal? MovingS { get; init; }

	/// <summary>Gets the average pace in seconds per kilometre (1 decimal), from the average speed when it is positive.</summary>
	public decimal? AvgPaceSPerKm { get; init; }

	/// <summary>Gets the elevation gain in metres (1 decimal).</summary>
	public decimal? ElevationGainM { get; init; }

	/// <summary>Gets the average heart rate.</summary>
	public int? AvgHrBpm { get; init; }

	/// <summary>Gets the maximum heart rate.</summary>
	public int? MaxHrBpm { get; init; }

	/// <summary>Gets the average power in watts.</summary>
	public int? AvgPowerW { get; init; }

	/// <summary>Gets the average respiration rate (1 decimal).</summary>
	public decimal? AvgRespiration { get; init; }

	/// <summary>Gets the aerobic training effect (1 decimal).</summary>
	public decimal? AerobicTe { get; init; }

	/// <summary>Gets the anaerobic training effect (1 decimal).</summary>
	public decimal? AnaerobicTe { get; init; }

	/// <summary>Gets the training load (1 decimal).</summary>
	public decimal? TrainingLoad { get; init; }

	/// <summary>Gets the fastest kilometre in seconds (1 decimal).</summary>
	public decimal? Fastest1kS { get; init; }

	/// <summary>Gets the fastest five kilometres in seconds (1 decimal).</summary>
	public decimal? Fastest5kS { get; init; }

	/// <summary>Gets the watts per heart-rate beat (2 decimals).</summary>
	public decimal? WPerBpm { get; init; }

	/// <summary>Gets the aerobic decoupling in percent (2 decimals).</summary>
	public decimal? DecouplingPercent { get; init; }

	/// <summary>Gets where the heart rate came from: <c>strap</c>, <c>optical</c> or <c>unknown</c>.</summary>
	public required string HrSource { get; init; }

	/// <summary>Gets the minutes in zone 1 (1 decimal); <see langword="null"/> without zone seconds.</summary>
	public decimal? Z1Min { get; init; }

	/// <summary>Gets the minutes in zone 2 (1 decimal); <see langword="null"/> without zone seconds.</summary>
	public decimal? Z2Min { get; init; }

	/// <summary>Gets the minutes in zone 3 (1 decimal); <see langword="null"/> without zone seconds.</summary>
	public decimal? Z3Min { get; init; }

	/// <summary>Gets the minutes in zone 4 (1 decimal); <see langword="null"/> without zone seconds.</summary>
	public decimal? Z4Min { get; init; }

	/// <summary>Gets the minutes in zone 5 (1 decimal); <see langword="null"/> without zone seconds.</summary>
	public decimal? Z5Min { get; init; }

	/// <summary>Gets the sets over every stored entry; strength sessions only.</summary>
	public int? Sets { get; init; }

	/// <summary>Gets the repetitions over every stored entry; strength sessions only.</summary>
	public int? Reps { get; init; }

	/// <summary>Gets the tonnage in kilograms (1 decimal), as the strength progression sums it; strength sessions only.</summary>
	public decimal? TonnageKg { get; init; }

	/// <summary>Gets the exercises in entry order; empty for an activity that is not a strength session.</summary>
	public required IReadOnlyList<ActivityExerciseDto> Exercises { get; init; }
}
