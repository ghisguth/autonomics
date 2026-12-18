using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Autonomics.Models;

/// <summary>What the double-progression advisor says of one configured exercise after its latest session (docs/architecture/ANALYTICS.md §6).</summary>
[JsonConverter(typeof(StrictJsonStringEnumConverter))]
public enum StrengthAdviceVerdict
{
	/// <summary>Every working set reached the top of the rep range: add load.</summary>
	[JsonStringEnumMemberName("addLoad")]
	AddLoad,

	/// <summary>The reps landed mid-range: keep the weight.</summary>
	[JsonStringEnumMemberName("hold")]
	Hold,

	/// <summary>Every working set reached two reps over the top of the range: the weight is too light.</summary>
	[JsonStringEnumMemberName("tooLight")]
	TooLight,
}

/// <summary>The advisor's verdict on one configured exercise, with the working sets it read and the session they came from.</summary>
public sealed class StrengthAdviceDto
{
	/// <summary>Gets the verdict.</summary>
	public required StrengthAdviceVerdict Verdict { get; init; }

	/// <summary>Gets the configured rep range the verdict was judged against.</summary>
	public required int MinReps { get; init; }

	/// <summary>Gets the configured top of the rep range.</summary>
	public required int MaxReps { get; init; }

	/// <summary>Gets the configured load increment, or <see langword="null"/> when the user gave none.</summary>
	public decimal? IncrementKg { get; init; }

	/// <summary>Gets the weight to suggest for an <c>addLoad</c> (one increment) or <c>tooLight</c> (two increments) verdict; <see langword="null"/> for <c>hold</c>, a bodyweight exercise or a missing increment.</summary>
	public decimal? SuggestedWeightKg { get; init; }

	/// <summary>Gets the activity of the latest session whose FIT sets carry the exercise.</summary>
	public required long SessionActivityId { get; init; }

	/// <summary>Gets the local day of that session.</summary>
	public required DateOnly SessionDate { get; init; }

	/// <summary>Gets the working sets the verdict was computed from, in file order: warm-up sets left out.</summary>
	public required IReadOnlyList<StrengthAdviceSetDto> WorkingSets { get; init; }

	/// <summary>Gets how many sets of that session were excluded as warm-ups (below 80 % of the session's top weight, or without a weight).</summary>
	public required int WarmupSetsIgnored { get; init; }
}

/// <summary>One working set of the advice's session, as the FIT file holds it.</summary>
public sealed class StrengthAdviceSetDto
{
	/// <summary>Gets the repetitions; a working set always has at least one.</summary>
	public required int Reps { get; init; }

	/// <summary>Gets the weight in kilograms, or <see langword="null"/> for a bodyweight set.</summary>
	public decimal? WeightKg { get; init; }
}