using System;

namespace Autonomics.Garmin.Auth;

/// <summary>The DI-OAuth2 tokens of one session: the access token, the rotating refresh token, the client id they were issued to and when the access token expires. <see cref="ToString"/> shows no values, so a log or a test failure cannot leak them.</summary>
public sealed class GarminTokenSet
{
	/// <summary>A sync refreshes the access token when it expires within this margin.</summary>
	public static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(5);

	public GarminTokenSet(string accessToken, string? refreshToken, string clientId, DateTimeOffset accessExpiresAt)
	{
		AccessToken = accessToken;
		RefreshToken = refreshToken;
		ClientId = clientId;
		AccessExpiresAt = accessExpiresAt;
	}

	public string AccessToken { get; }

	public string? RefreshToken { get; }

	public string ClientId { get; }

	/// <summary>The access token's <c>exp</c>; else the time of issue plus <c>expires_in</c>; else the time of issue, which forces a refresh at the next sync.</summary>
	public DateTimeOffset AccessExpiresAt { get; }

	/// <summary>Whether the access token is within <see cref="RefreshMargin"/> of its expiry (or past it).</summary>
	/// <param name="now">The current time.</param>
	/// <returns>True when the token must be refreshed before a Connect call.</returns>
	public bool NeedsRefresh(DateTimeOffset now) => AccessExpiresAt - now <= RefreshMargin;

	public override string ToString() => "GarminTokenSet(values hidden)";
}
