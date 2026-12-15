namespace Autonomics.Garmin.Fit;

/// <summary>One FIT <c>set</c> message of a strength session, in file order, with the values as the file holds them.</summary>
/// <param name="Category">The exercise category name, or <see langword="null"/> for missing, invalid or undefined.</param>
/// <param name="Exercise">The exercise name in words.</param>
/// <param name="Reps">The repetitions, <see langword="null"/> when the file has none.</param>
/// <param name="WeightKg">The weight in kilograms (4 decimals), <see langword="null"/> when the file has none.</param>
/// <param name="DurationS">The duration in seconds (3 decimals), <see langword="null"/> when the file has none.</param>
public sealed record FitStrengthSet(string? Category, string Exercise, int? Reps, decimal? WeightKg, decimal? DurationS);
