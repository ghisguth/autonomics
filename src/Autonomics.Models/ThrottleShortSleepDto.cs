namespace Autonomics.Models;

/// <summary>The non-voting short-sleep signal of a Readiness Throttle day: whether any recent night fell under the short-sleep threshold.</summary>
public sealed class ThrottleShortSleepDto
{
	/// <summary>Gets the verdict of the short-sleep rule.</summary>
	public required ThrottleVerdict Verdict { get; init; }

	/// <summary>Gets the shortest sleep duration in the window, in seconds; <see langword="null"/> when no night in the window has sleep data.</summary>
	public int? ShortestSleepS { get; init; }

	/// <summary>Gets how many nights in the window have a sleep duration.</summary>
	public required int NightsInWindow { get; init; }
}
