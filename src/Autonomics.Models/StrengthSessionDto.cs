using System;

namespace Autonomics.Models;

/// <summary>One strength session. A value is <see langword="null"/> when the sources do not support it, never 0.</summary>
public sealed class StrengthSessionDto
{
	/// <summary>Gets the Garmin activity id.</summary>
	public required long ActivityId { get; init; }

	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the elapsed time in whole seconds.</summary>
	public decimal? DurationS { get; init; }

	/// <summary>Gets the moving time in whole seconds.</summary>
	public decimal? MovingS { get; init; }

	/// <summary>Gets the sets over every stored exercise entry (<c>UNKNOWN</c>, <c>CARDIO</c> and <c>REST</c> included); <see langword="null"/> when no entry has a count.</summary>
	public int? Sets { get; init; }

	/// <summary>Gets the repetitions over every stored exercise entry; <see langword="null"/> when no entry has a count.</summary>
	public int? Reps { get; init; }

	/// <summary>Gets the tonnage in kilograms (1 decimal) over every stored exercise entry; <see langword="null"/> when no entry has a positive volume.</summary>
	public decimal? TonnageKg { get; init; }

	/// <summary>Gets the average heart rate.</summary>
	public int? AvgHrBpm { get; init; }

	/// <summary>Gets the maximum heart rate.</summary>
	public int? MaxHrBpm { get; init; }

	/// <summary>Gets the anaerobic training effect (1 decimal).</summary>
	public decimal? AnaerobicTe { get; init; }

	/// <summary>Gets the training load (1 decimal).</summary>
	public decimal? TrainingLoad { get; init; }
}
