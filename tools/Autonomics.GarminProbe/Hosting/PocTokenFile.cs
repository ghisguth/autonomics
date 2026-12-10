using System.Text.Json;

using Autonomics.Garmin.Auth;

namespace Autonomics.GarminProbe.Hosting;

/// <summary>The probe's only reader of garminconnect's token JSON (di_token, di_refresh_token, di_client_id). Production never imports tokens.</summary>
internal static class PocTokenFile
{
	/// <summary>Reads garminconnect's token JSON.</summary>
	/// <param name="json">The file content.</param>
	/// <param name="now">The current time, the expiry of an access token that has no <c>exp</c> claim.</param>
	/// <returns>The tokens, or null when the JSON is malformed or has no access token or client id.</returns>
	public static GarminTokenSet? TryParse(string json, DateTimeOffset now)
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
			return clientId is null ? null : new GarminTokenSet(access, refresh, clientId, Jwt.ReadExpiry(access) ?? now);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static string? Read(JsonElement root, string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
