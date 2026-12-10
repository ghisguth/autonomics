using System;
using System.Collections.Generic;
using System.Globalization;

namespace Autonomics.Controllers;

/// <summary>The inclusive local-day range (<c>from</c>, <c>to</c> query parameters) of the read routes.</summary>
internal static class DateRange
{
	/// <summary>The most days a range may span (about ten years); it bounds the work and the size of one response.</summary>
	public const int MaxDays = 3660;

	private const int FirstYear = 1900;
	private const int LastYear = 2200;

	/// <summary>Parses and checks a range; both ends are required ISO dates (<c>yyyy-MM-dd</c>) and <c>to</c> is not before <c>from</c>.</summary>
	/// <param name="from">The raw <c>from</c> value.</param>
	/// <param name="to">The raw <c>to</c> value.</param>
	/// <param name="range">The range when valid.</param>
	/// <returns>The field errors; empty when valid.</returns>
	public static Dictionary<string, string[]> TryParse(string? from, string? to, out (DateOnly From, DateOnly To) range)
	{
		var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
		var fromOk = TryParseDay(from, "from", errors, out var fromDay);
		var toOk = TryParseDay(to, "to", errors, out var toDay);
		range = (fromDay, toDay);
		if (fromOk && toOk && toDay < fromDay)
		{
			errors["to"] = ["Must not be before from."];
		}
		else if (fromOk && toOk && toDay.DayNumber - fromDay.DayNumber >= MaxDays)
		{
			errors["to"] = [$"Must be less than {MaxDays} days after from."];
		}

		return errors;
	}

	/// <summary>Keeps the baseline arithmetic away from the ends of <see cref="DateOnly"/>: files an error unless the year is between 1900 and 2200.</summary>
	/// <param name="day">The day to check.</param>
	/// <param name="field">The field name the error is filed under.</param>
	/// <param name="errors">Receives the field error when unsupported.</param>
	public static void CheckSupported(DateOnly day, string field, Dictionary<string, string[]> errors)
	{
		ArgumentNullException.ThrowIfNull(errors);
		if (day.Year is < FirstYear or > LastYear)
		{
			errors[field] = [$"Must be a year between {FirstYear} and {LastYear}."];
		}
	}

	/// <summary>Parses one required ISO date (<c>yyyy-MM-dd</c>).</summary>
	/// <param name="value">The raw value.</param>
	/// <param name="name">The field name the error is filed under.</param>
	/// <param name="errors">Receives the field error when invalid.</param>
	/// <param name="day">The day when valid.</param>
	/// <returns><see langword="true"/> when valid.</returns>
	internal static bool TryParseDay(string? value, string name, Dictionary<string, string[]> errors, out DateOnly day)
	{
		day = default;
		if (string.IsNullOrWhiteSpace(value))
		{
			errors[name] = ["Is required (yyyy-MM-dd)."];
			return false;
		}

		if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day))
		{
			errors[name] = ["Must be a date (yyyy-MM-dd)."];
			return false;
		}

		return true;
	}
}
