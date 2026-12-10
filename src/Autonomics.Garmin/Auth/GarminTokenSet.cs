namespace Autonomics.Garmin.Auth;

/// <summary>The DI-OAuth2 tokens of one session. <see cref="ToString"/> shows no values, so a log or a test failure cannot leak them.</summary>
public sealed class GarminTokenSet
{
	public GarminTokenSet(string accessToken, string? refreshToken, string clientId)
	{
		AccessToken = accessToken;
		RefreshToken = refreshToken;
		ClientId = clientId;
	}

	public string AccessToken { get; }

	public string? RefreshToken { get; }

	public string ClientId { get; }

	public override string ToString() => "GarminTokenSet(values hidden)";
}
