using System.Collections.Generic;
using System.Linq;

using Dynastream.Fit;

namespace Autonomics.Garmin.Fit;

/// <summary>Reads the sets of a strength session out of a stored activity zip, with the SDK exercise names.</summary>
public static class FitStrengthSetExtractor
{
	/// <summary>Extracts every active set in file order.</summary>
	/// <param name="zipBytes">The original activity zip.</param>
	/// <returns>The sets, or <see langword="null"/> when the zip holds no FIT file.</returns>
	public static IReadOnlyList<FitStrengthSet>? Extract(byte[] zipBytes)
	{
		var content = FitReader.Read(zipBytes);
		if (content is null)
		{
			return null;
		}

		return [.. content.Sets.Where(s => s.SetType == SetType.Active).Select(ToSet)];
	}

	private static FitStrengthSet ToSet(FitRawSet set)
	{
		var (category, exercise) = ExerciseNames.Of(set.Category, set.SubCategory);
		return new FitStrengthSet(category, exercise, set.Reps, set.WeightKg is { } weight ? decimal.Round((decimal)weight, 4) : null, set.DurationS is { } duration ? decimal.Round((decimal)duration, 3) : null);
	}
}
