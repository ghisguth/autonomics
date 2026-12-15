namespace Autonomics.Garmin.Fit;

/// <summary>One FIT <c>set</c> message as the decoder reads it: the set type and the category, subcategory, repetitions, weight and duration fields.</summary>
/// <param name="SetType">The SDK <c>SetType</c> constant (0 rest, 1 active).</param>
/// <param name="Category">The category number at index 0, <see langword="null"/> when the message has none.</param>
/// <param name="SubCategory">The subcategory number at index 0, <see langword="null"/> when the message has none.</param>
/// <param name="Reps">The repetitions.</param>
/// <param name="WeightKg">The weight in kilograms as a float.</param>
/// <param name="DurationS">The duration in seconds as a float.</param>
internal sealed record FitRawSet(byte? SetType, ushort? Category, ushort? SubCategory, int? Reps, float? WeightKg, float? DurationS);
