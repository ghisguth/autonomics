using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Autonomics.MockGarmin;

/// <summary>The DI-OAuth2 token endpoint of GARMIN.md §6: the service-ticket exchange and the rotating refresh the probe's <c>DiTokenClient</c> sends.</summary>
public static class DiTokenEndpoints
{
	public const string ServiceTicketGrant = "https://connectapi.garmin.com/di-oauth2-service/oauth/grant/service_ticket";

	private const string RefreshGrant = "refresh_token";

	public static void MapDiTokenRoutes(this WebApplication app)
	{
		ArgumentNullException.ThrowIfNull(app);
		app.MapPost("/di-oauth2-service/oauth/token", async (HttpContext context, AuthState auth) =>
		{
			if (!context.Request.HasFormContentType)
			{
				return Error("invalid_request", StatusCodes.Status400BadRequest);
			}

			var form = await context.Request.ReadFormAsync(context.RequestAborted).ConfigureAwait(false);
			var grantType = form["grant_type"].ToString();
			if (grantType is not (ServiceTicketGrant or RefreshGrant))
			{
				return Error("unsupported_grant_type", StatusCodes.Status400BadRequest);
			}

			var clientId = form["client_id"].ToString();
			if (clientId.Length == 0 || BasicClientId(context) != clientId || !auth.Settings.AcceptsClient(clientId))
			{
				return Error("invalid_client", StatusCodes.Status401Unauthorized);
			}

			var grant = grantType == RefreshGrant
				? auth.Refresh(form["refresh_token"].ToString(), clientId)
				: auth.Exchange(form["service_ticket"].ToString(), form["service_url"].ToString(), clientId);
			return grant is null ? Error("invalid_grant", StatusCodes.Status400BadRequest) : Results.Json(Body(grant));
		});

		app.MapDelete("/mock/auth/sessions", (AuthState auth) =>
		{
			auth.RevokeAll();
			return Results.NoContent();
		});
	}

	private static JsonObject Body(TokenGrant grant)
	{
		var body = new JsonObject
		{
			["access_token"] = grant.AccessToken,
			["token_type"] = "bearer",
			["refresh_token"] = grant.RefreshToken,
			["expires_in"] = grant.ExpiresInSeconds,
		};
		if (grant is { MfaToken: { } token, MfaExpiresAt: { } expires })
		{
			body["mfa_token"] = token;
			body["mfa_expiration_timestamp"] = expires.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
			body["mfa_expiration_timestamp_millis"] = expires.ToUnixTimeMilliseconds();
		}

		return body;
	}

	private static string? BasicClientId(HttpContext context)
	{
		if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var header) || header is not { Scheme: "Basic", Parameter: { } parameter })
		{
			return null;
		}

		try
		{
			var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(parameter));
			return decoded[..Math.Max(decoded.IndexOf(':', StringComparison.Ordinal), 0)];
		}
		catch (FormatException)
		{
			return null;
		}
	}

	private static IResult Error(string error, int status) => Results.Json(new { error }, statusCode: status);
}
