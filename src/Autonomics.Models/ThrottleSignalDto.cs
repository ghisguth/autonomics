namespace Autonomics.Models;

/// <summary>One signal (HRV, sleep or readiness) of a Readiness Throttle day: what was measured, what it was judged against, and the verdict.</summary>
public sealed class ThrottleSignalDto
{
	/// <summary>Gets the verdict of the signal's rule.</summary>
	public required ThrottleVerdict Verdict { get; init; }

	/// <summary>Gets the signal's recent average (HRV 7 days, sleep and readiness 3 days); <see langword="null"/> when the window has no value.</summary>
	public double? Value { get; init; }

	/// <summary>Gets the mean of the baseline window's daily values; <see langword="null"/> under <c>minimumBaselineDays</c> values.</summary>
	public double? Baseline { get; init; }

	/// <summary>Gets the line the value is judged against (HRV: baseline minus the SD multiple; sleep and readiness: the floor percentile); <see langword="null"/> without a baseline.</summary>
	public double? Threshold { get; init; }

	/// <summary>Gets how many daily values the baseline window held.</summary>
	public required int BaselineCount { get; init; }

	/// <summary>Gets the readiness average ending the day before (the "falling" test); always <see langword="null"/> on HRV and sleep.</summary>
	public double? PreviousValue { get; init; }

	/// <summary>
	/// Gets, on HRV only, how many of the days with a status in the status window are LOW, UNBALANCED or POOR (<c>0</c> when none is);
	/// <see langword="null"/> when no day of the window has a status, and always on sleep and readiness.
	/// </summary>
	public int? LowStatusDays { get; init; }
}
