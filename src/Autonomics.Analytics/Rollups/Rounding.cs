using System;
using System.Collections.Generic;
using System.Linq;

namespace Autonomics.Analytics.Rollups;

/// <summary>Output rounding and the null-aware aggregates: a daily value that no day has is <see langword="null"/>, never 0.</summary>
internal static class Rounding
{
	/// <summary>Rounds away from zero.</summary>
	/// <param name="value">The value.</param>
	/// <param name="decimals">The decimals to keep.</param>
	/// <returns>The rounded value.</returns>
	public static decimal Round(decimal value, int decimals) => Math.Round(value, decimals, MidpointRounding.AwayFromZero);

	/// <summary>The mean of the non-missing values, rounded to one decimal.</summary>
	/// <param name="days">The days.</param>
	/// <param name="select">The value of a day.</param>
	/// <returns>The mean, or <see langword="null"/> when no day has a value.</returns>
	public static decimal? Mean(IReadOnlyCollection<WellnessDay> days, Func<WellnessDay, decimal?> select)
	{
		var values = days.Select(select).OfType<decimal>().ToList();
		return values.Count == 0 ? null : Round(values.Sum() / values.Count, 1);
	}

	/// <summary>The sum of the non-missing values.</summary>
	/// <param name="days">The days.</param>
	/// <param name="select">The value of a day.</param>
	/// <param name="decimals">The decimals to keep.</param>
	/// <returns>The sum, or <see langword="null"/> when no day has a value.</returns>
	public static decimal? Sum(IReadOnlyCollection<WellnessDay> days, Func<WellnessDay, decimal?> select, int decimals = 0)
	{
		var values = days.Select(select).OfType<decimal>().ToList();
		return values.Count == 0 ? null : Round(values.Sum(), decimals);
	}
}
