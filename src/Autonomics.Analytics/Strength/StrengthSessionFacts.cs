using System;
using System.Collections.Generic;

namespace Autonomics.Analytics.Strength;

/// <summary>The <c>activities</c> values and exercise entries the strength progression reads for one session.</summary>
public sealed class StrengthSessionFacts
{
	/// <summary>Gets the Garmin activity id.</summary>
	public required long ActivityId { get; init; }

	/// <summary>Gets the local start time.</summary>
	public required DateTime StartTimeLocal { get; init; }

	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the Garmin type key.</summary>
	public string? TypeKey { get; init; }

	/// <summary>Gets the sha256 of the stored FIT zip, or <see langword="null"/> when the activity has no FIT file; the advisor reads the sets out of it.</summary>
	public string? FitSha256 { get; init; }

	/// <summary>Gets the stored workout type (wire name); set exactly for runs.</summary>
	public string? WorkoutType { get; init; }

	/// <summary>Gets the activity name, which names the routine.</summary>
	public string? Name { get; init; }

	/// <summary>Gets the elapsed time in seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the moving time in seconds.</summary>
	public decimal? MovingS { get; init; }

	/// <summary>Gets the average heart rate.</summary>
	public int? AvgHrBpm { get; init; }

	/// <summary>Gets the maximum heart rate.</summary>
	public int? MaxHrBpm { get; init; }

	/// <summary>Gets the anaerobic training effect.</summary>
	public decimal? AnaerobicTe { get; init; }

	/// <summary>Gets the training load.</summary>
	public decimal? TrainingLoad { get; init; }

	/// <summary>Gets every stored exercise entry of the session, in entry order.</summary>
	public IReadOnlyList<StrengthSetFacts> Sets { get; init; } = [];
}
