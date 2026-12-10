namespace Autonomics.Garmin.Auth;

/// <summary>The refresh worked; store the new set before any Connect call.</summary>
/// <param name="Tokens">The rotated tokens.</param>
public sealed record GarminRefreshRefreshed(GarminTokenSet Tokens) : GarminRefreshResult
{
	public sealed override string ToString() => "GarminRefreshRefreshed(tokens hidden)";
}
