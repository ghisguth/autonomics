namespace Autonomics.Garmin.Auth;

/// <summary>Logged in; store the set.</summary>
/// <param name="Tokens">The tokens of the new session.</param>
public sealed record GarminLoginConnected(GarminTokenSet Tokens) : GarminLoginResult
{
	public sealed override string ToString() => "GarminLoginConnected(tokens hidden)";
}
