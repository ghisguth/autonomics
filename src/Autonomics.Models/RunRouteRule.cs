namespace Autonomics.Models;

/// <summary>
/// One user-defined long-run route (docs/architecture/ANALYTICS.md §5): a run belongs to the route when its activity
/// name matches <see cref="NamePattern"/> and its total elevation gain falls in the band. The first rule that matches
/// wins; the display <see cref="Name"/> is what the API, the export and the UI show — the raw Garmin activity name
/// never does.
/// </summary>
public sealed class RunRouteRule
{
	/// <summary>Gets the display name, unique within the list.</summary>
	public required string Name { get; init; }

	/// <summary>Gets a regular expression the activity name must match; <see langword="null"/> matches any name.</summary>
	public string? NamePattern { get; init; }

	/// <summary>Gets the minimum total elevation gain in metres, inclusive.</summary>
	public double? MinElevationGainM { get; init; }

	/// <summary>Gets the maximum total elevation gain in metres, inclusive.</summary>
	public double? MaxElevationGainM { get; init; }
}
