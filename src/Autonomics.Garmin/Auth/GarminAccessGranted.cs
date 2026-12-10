namespace Autonomics.Garmin.Auth;

/// <summary>A fresh access token.</summary>
/// <param name="AccessToken">The token.</param>
public sealed record GarminAccessGranted(string AccessToken) : GarminAccess
{
	public sealed override string ToString() => "GarminAccessGranted(token hidden)";
}
