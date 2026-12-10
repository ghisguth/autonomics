using System;

namespace Autonomics.Sync;

/// <summary>The sync's settings (configuration section <c>Sync</c>).</summary>
internal sealed class SyncOptions
{
	/// <summary>The configuration section.</summary>
	public const string Section = "Sync";

	/// <summary>Gets or sets the wait between two Garmin requests; zero or less waits not at all.</summary>
	public TimeSpan RequestDelay { get; set; } = TimeSpan.FromSeconds(1);
}
