namespace Autonomics.Analytics;

/// <summary>
/// The Readiness Throttle's configuration (stored in <c>app_settings.throttle</c> from M1). Only the data-sufficiency
/// rule exists in the bootstrap; the baseline-relative rules arrive with the engine task.
/// </summary>
public sealed class ThrottleSettings
{
	/// <summary>Gets how many of the three signals must be present before a verdict is attempted.</summary>
	public int MinimumSignals { get; init; } = 2;
}
