using System;

namespace Autonomics.Sync;

/// <summary>The bound of a window's seven-day minimum (<see cref="SyncWindow.MinDays"/>): the retry bound of <c>SyncService.ResumeFrom</c>.</summary>
internal static class SyncWindowBounds
{
	/// <summary>The oldest day a window's seven-day minimum leaves out: a retry day at or before it is held for one retry.</summary>
	/// <param name="windowTo">The window's last day.</param>
	/// <returns>The day <c>windowTo</c> minus <c>MinDays - 1</c>.</returns>
	public static DateOnly LeftOut(DateOnly windowTo) => windowTo.AddDays(1 - SyncWindow.MinDays);
}
