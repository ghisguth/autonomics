using System;

namespace Autonomics.Models;

/// <summary>The tunable settings, as <c>GET /api/settings</c> returns them and <c>PUT /api/settings</c> replaces them.</summary>
public sealed class SettingsDto
{
	/// <summary>Gets the Readiness Throttle settings.</summary>
	public ThrottleSettings Throttle { get; init; } = new();

	/// <summary>Gets the run-classification settings.</summary>
	public RunClassificationSettings RunClassification { get; init; } = new();

	/// <summary>Gets the personal targets.</summary>
	public TargetSettings Targets { get; init; } = new();

	/// <summary>Gets the strength progression advisor's per-exercise rep ranges.</summary>
	public StrengthSettings Strength { get; init; } = new();

	/// <summary>Gets the training block calendar: the blocks, their waves and the re-test dates.</summary>
	public TrainingCalendarSettings TrainingCalendar { get; init; } = new();

	/// <summary>Gets when the settings were last replaced, or <see langword="null"/> before the first PUT; ignored on PUT.</summary>
	public DateTimeOffset? UpdatedAt { get; init; }
}
