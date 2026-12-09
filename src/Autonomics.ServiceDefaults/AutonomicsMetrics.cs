namespace Autonomics.ServiceDefaults;

/// <summary>
/// The application's own OpenTelemetry meter. Instruments (sync runs, projection durations) are added to it by the
/// features that emit them; registering the meter in <see cref="HostingExtensions"/> means they are exported by the
/// act of being created.
/// </summary>
public static class AutonomicsMetrics
{
	/// <summary>The meter name every Autonomics instrument is created under.</summary>
	public const string MeterName = "Autonomics";
}
