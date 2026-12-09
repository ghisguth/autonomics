using System;

namespace Autonomics.Models;

/// <summary>The Readiness Throttle for one calendar day: the condition, its directive and the three signals behind it.</summary>
public sealed class ThrottleDayDto
{
	/// <summary>Gets the local day.</summary>
	public required DateOnly Date { get; init; }

	/// <summary>Gets the condition.</summary>
	public required ThrottleCondition Condition { get; init; }

	/// <summary>Gets the training directive; <see langword="null"/> when the condition is unknown.</summary>
	public string? Directive { get; init; }

	/// <summary>Gets the HRV signal.</summary>
	public required ThrottleSignalDto Hrv { get; init; }

	/// <summary>Gets the sleep signal.</summary>
	public required ThrottleSignalDto Sleep { get; init; }

	/// <summary>Gets the readiness signal.</summary>
	public required ThrottleSignalDto Readiness { get; init; }
}
