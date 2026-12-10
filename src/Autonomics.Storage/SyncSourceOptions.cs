namespace Autonomics.Storage;

/// <summary>
/// Which Garmin the sync reads, and so the <c>source</c> its writes carry (configuration <c>Sync:Source</c>): <c>sync</c> (the real one, the default) or <c>mock</c>
/// (MockGarmin, Development only; the app refuses to start otherwise). A mock write never replaces a row of another source.
/// </summary>
public sealed class SyncSourceOptions
{
	/// <summary>The configuration section, shared with the sync's own options.</summary>
	public const string Section = "Sync";

	/// <summary>The value of the real sync.</summary>
	public const string Real = "sync";

	/// <summary>The value of a sync that reaches only MockGarmin.</summary>
	public const string Mock = "mock";

	/// <summary>Gets or sets the source of every row the sync writes: <see cref="Real"/> or <see cref="Mock"/>.</summary>
	public string Source { get; set; } = Real;
}
