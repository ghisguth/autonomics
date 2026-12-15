namespace Autonomics.Analytics.Activities;

/// <summary>One FIT set of a strength session as the route read it: the SDK category and exercise names and the values as the file holds them.</summary>
/// <param name="Category">The exercise category name, or <see langword="null"/> for missing, invalid or undefined.</param>
/// <param name="Exercise">The exercise name in words.</param>
/// <param name="Reps">The repetitions, <see langword="null"/> when the file has none.</param>
/// <param name="WeightKg">The weight in kilograms, <see langword="null"/> when the file has none.</param>
/// <param name="DurationS">The duration in seconds, <see langword="null"/> when the file has none.</param>
public sealed record FitSetFacts(string? Category, string Exercise, int? Reps, decimal? WeightKg, decimal? DurationS);
