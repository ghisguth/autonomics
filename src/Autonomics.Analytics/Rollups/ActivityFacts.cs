using System;

namespace Autonomics.Analytics.Rollups;

/// <summary>The <c>activities</c> values a rollup reads for one activity.</summary>
public sealed class ActivityFacts
{
	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the Garmin type key.</summary>
	public string? TypeKey { get; init; }

	/// <summary>Gets the stored workout type; set exactly for runs.</summary>
	public string? WorkoutType { get; init; }

	/// <summary>Gets the distance in metres.</summary>
	public decimal? DistanceM { get; init; }

	/// <summary>Gets the elapsed time in seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the moving time in seconds.</summary>
	public decimal? MovingS { get; init; }

	/// <summary>Gets the training load.</summary>
	public decimal? TrainingLoad { get; init; }
}
