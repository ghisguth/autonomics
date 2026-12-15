using System;

namespace Autonomics.Sync;

/// <summary>The sync's settings (configuration section <c>Sync</c>).</summary>
internal sealed class SyncOptions
{
	/// <summary>The configuration section.</summary>
	public const string Section = "Sync";

	/// <summary>Gets or sets the wait between two Garmin requests; zero or less waits not at all.</summary>
	public TimeSpan RequestDelay { get; set; } = TimeSpan.FromSeconds(1);

	/// <summary>Gets or sets how many calls in a row may fail with a 5xx or a transport error before the run stops; at least 1.</summary>
	public int MaxConsecutiveOutages { get; set; } = 5;

	/// <summary>Gets or sets the wait between two chunks of a backfill job; zero or less waits not at all.</summary>
	public TimeSpan BackfillPause { get; set; } = TimeSpan.FromMinutes(10);
}
