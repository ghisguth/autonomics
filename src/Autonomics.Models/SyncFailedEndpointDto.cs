namespace Autonomics.Models;

/// <summary>One endpoint of a sync run that had failed calls, from the run's per-endpoint counts.</summary>
public sealed class SyncFailedEndpointDto
{
	/// <summary>Gets the section of the counts: <c>daily</c>, <c>profile</c> or <c>activities</c>.</summary>
	public required string Section { get; init; }

	/// <summary>Gets the endpoint key within the section (<c>activities</c> for the activity list).</summary>
	public required string Name { get; init; }

	/// <summary>Gets the number of failed calls.</summary>
	public required int Failed { get; init; }
}
