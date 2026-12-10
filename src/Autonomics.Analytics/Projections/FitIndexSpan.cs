using System;
using System.Collections.Generic;

namespace Autonomics.Analytics.Projections;

/// <summary>The first and the last reading time of one FitIndex file, local and without a zone, both inclusive.</summary>
/// <param name="First">The earliest reading.</param>
/// <param name="Last">The latest reading.</param>
public readonly record struct FitIndexSpan(DateTime First, DateTime Last)
{
	/// <summary>Gets the span of the readings.</summary>
	/// <param name="readings">The rows of one file.</param>
	/// <returns>The span, or <see langword="null"/> for a file with no readings.</returns>
	public static FitIndexSpan? Of(IEnumerable<FitIndexReading> readings)
	{
		ArgumentNullException.ThrowIfNull(readings);
		DateTime? first = null;
		DateTime? last = null;
		foreach (var reading in readings)
		{
			var time = reading.MeasuredLocal;
			if (first is null || time < first)
			{
				first = time;
			}

			if (last is null || time > last)
			{
				last = time;
			}
		}

		return first is { } f && last is { } l ? new FitIndexSpan(f, l) : null;
	}
}
