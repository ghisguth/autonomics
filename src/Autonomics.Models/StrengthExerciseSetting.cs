namespace Autonomics.Models;

/// <summary>One configured exercise: the working-set rep range that decides the verdict, and the weight step an <c>addLoad</c> or <c>tooLight</c> verdict suggests.</summary>
public sealed class StrengthExerciseSetting
{
	/// <summary>Gets the exercise name as the Strength page's matrix shows it, matched case-insensitively.</summary>
	public required string Exercise { get; init; }

	/// <summary>Gets the bottom of the working-set rep range; every working set must reach it for a verdict other than <c>hold</c>.</summary>
	public required int MinReps { get; init; }

	/// <summary>Gets the top of the working-set rep range; reaching it on every working set is <c>addLoad</c>, two over it is <c>tooLight</c>.</summary>
	public required int MaxReps { get; init; }

	/// <summary>Gets the weight step the verdict suggests adding, or <see langword="null"/> when the user gave none or the exercise is bodyweight.</summary>
	public decimal? IncrementKg { get; init; }
}
