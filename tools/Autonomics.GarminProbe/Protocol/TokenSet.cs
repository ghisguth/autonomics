using System.Text.Json;

namespace Autonomics.GarminProbe.Protocol;

/// <summary>The DI tokens of one session. <see cref="ToString"/> shows no values, so a log or a test failure cannot leak them.</summary>
public sealed class TokenSet
{
	public TokenSet(string accessToken, string? refreshToken, string? clientId)
	{
		AccessToken = accessToken;
		RefreshToken = refreshToken;
		ClientId = clientId;
	}

	public string AccessToken { get; }

	public string? RefreshToken { get; }

	public string? ClientId { get; }

	/// <summary>Reads garminconnect's token JSON (di_token, di_refresh_token, di_client_id).</summary>
	/// <param name="json">The file content.</param>
	/// <returns>The tokens, or null when the JSON is malformed or has no access token.</returns>
	public static TokenSet? TryParse(string json)
	{
		try
		{
			using var document = JsonDocument.Parse(json);
			var root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object)
			{
				return null;
			}

			var access = Read(root, "di_token");
			if (string.IsNullOrEmpty(access))
			{
				return null;
			}

			var refresh = Read(root, "di_refresh_token");
			var clientId = Read(root, "di_client_id") ?? Jwt.ReadClientId(access);
			return new TokenSet(access, refresh, clientId);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public override string ToString() => "TokenSet(values hidden)";

	private static string? Read(JsonElement root, string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
