using System;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Autonomics.Garmin.Auth;

/// <summary>Reads only client_id, exp and iat from a JWT payload; no other claim is ever returned.</summary>
internal static class Jwt
{
	public static string? ReadClientId(string token)
	{
		using var payload = ReadPayload(token);
		return payload is not null && payload.RootElement.TryGetProperty("client_id", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
	}

	/// <summary>The access token's expiry from the <c>exp</c> claim.</summary>
	/// <param name="token">The token.</param>
	/// <returns>The expiry, or null when the token is not a JWT or has no <c>exp</c>.</returns>
	public static DateTimeOffset? ReadExpiry(string token)
	{
		using var payload = ReadPayload(token);
		return payload is not null && payload.RootElement.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var seconds) && seconds is >= 0 and <= 253402300799 ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
	}

	/// <summary>The lifetime in seconds as <c>exp - iat</c>, else "opaque".</summary>
	/// <param name="token">The token.</param>
	/// <returns>The seconds as text, or "opaque".</returns>
	public static string Lifetime(string? token)
	{
		if (token is null)
		{
			return "opaque";
		}

		using var payload = ReadPayload(token);
		if (payload is not null
			&& payload.RootElement.TryGetProperty("exp", out var exp) && exp.TryGetInt64(out var expires)
			&& payload.RootElement.TryGetProperty("iat", out var iat) && iat.TryGetInt64(out var issued))
		{
			return (expires - issued).ToString(CultureInfo.InvariantCulture);
		}

		return "opaque";
	}

	private static JsonDocument? ReadPayload(string token)
	{
		var parts = token.Split('.');
		if (parts.Length < 2)
		{
			return null;
		}

		try
		{
			var text = parts[1].Replace('-', '+').Replace('_', '/');
			text = text.PadRight(text.Length + ((4 - (text.Length % 4)) % 4), '=');
			var document = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(text)));
			if (document.RootElement.ValueKind == JsonValueKind.Object)
			{
				return document;
			}

			document.Dispose();
			return null;
		}
		catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException)
		{
			return null;
		}
	}
}
