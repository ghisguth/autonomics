using System;
using System.Collections.Generic;

namespace Autonomics.Analytics.Projections;

/// <summary>
/// A set of disjoint closed intervals of local time, kept sorted and merged: two intervals become one only when they overlap or touch at the exact
/// same instant, never across a gap, so a time one tick outside every interval is not covered. Lookups are binary searches.
/// </summary>
public sealed class FitIndexSpanSet
{
	private readonly List<FitIndexSpan> _spans = [];

	/// <summary>Gets the merged intervals in ascending order.</summary>
	public IReadOnlyList<FitIndexSpan> Spans => _spans;

	/// <summary>Adds an interval, merging every interval it overlaps or touches.</summary>
	/// <param name="span">The interval.</param>
	public void Add(FitIndexSpan span)
	{
		var index = FirstEndingAtOrAfter(span.First);
		var first = span.First;
		var last = span.Last;
		var end = index;
		while (end < _spans.Count && _spans[end].First <= span.Last)
		{
			first = first < _spans[end].First ? first : _spans[end].First;
			last = last > _spans[end].Last ? last : _spans[end].Last;
			end++;
		}

		_spans.RemoveRange(index, end - index);
		_spans.Insert(index, new FitIndexSpan(first, last));
	}

	/// <summary>Tells whether a time lies inside an interval.</summary>
	/// <param name="time">The time.</param>
	/// <returns><see langword="true"/> when an interval holds it.</returns>
	public bool Contains(DateTime time) => Covers(new FitIndexSpan(time, time));

	/// <summary>Tells whether one merged interval holds the whole span.</summary>
	/// <param name="span">The span.</param>
	/// <returns><see langword="true"/> when no instant of the span lies outside the set.</returns>
	public bool Covers(FitIndexSpan span)
	{
		var index = FirstEndingAtOrAfter(span.First);
		return index < _spans.Count && _spans[index].First <= span.First && span.Last <= _spans[index].Last;
	}

	// The intervals are disjoint and sorted, so their ends are sorted too.
	private int FirstEndingAtOrAfter(DateTime time)
	{
		var low = 0;
		var high = _spans.Count;
		while (low < high)
		{
			var middle = low + ((high - low) / 2);
			if (_spans[middle].Last < time)
			{
				low = middle + 1;
			}
			else
			{
				high = middle;
			}
		}

		return low;
	}
}
