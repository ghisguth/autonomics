using System;

namespace Autonomics.Sync;

/// <summary>The first and last of the days added.</summary>
internal sealed class DayRange
{
	public DateOnly? Min { get; private set; }

	public DateOnly? Max { get; private set; }

	public void Add(DateOnly day)
	{
		Min = Min is { } min && min < day ? min : day;
		Max = Max is { } max && max > day ? max : day;
	}
}
