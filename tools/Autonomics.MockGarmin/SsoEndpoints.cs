namespace Autonomics.MockGarmin;

/// <summary>The mobile SSO login and MFA verify of GARMIN.md §6, the requests <c>MobileSsoLogin</c> of the M2.1 probe sends.</summary>
public static class SsoEndpoints
{
	public const string CookieName = "MOCK_SSO_SESSION";

	private const string ClientId = "GCM_IOS_DARK";

	public static void MapSsoRoutes(this WebApplication app)
	{
		ArgumentNullException.ThrowIfNull(app);
		app.MapPost("/mobile/api/login", (HttpContext context, LoginRequest body, AuthState auth) =>
		{
			if (!TryReadService(context, out var service))
			{
				return Results.Json(new { error = "invalid_request" }, statusCode: StatusCodes.Status400BadRequest);
			}

			var settings = auth.Settings;
			if (!string.Equals(body.Username, settings.Username, StringComparison.Ordinal) || !string.Equals(body.Password, settings.Password, StringComparison.Ordinal))
			{
				return Status("INVALID_USERNAME_PASSWORD", StatusCodes.Status401Unauthorized);
			}

			if (!settings.MfaRequired)
			{
				return Results.Json(new { responseStatus = new { type = "SUCCESSFUL" }, serviceTicketId = auth.IssueTicket(service) });
			}

			// The mock is plain HTTP, so the cookie is HttpOnly but not Secure.
			context.Response.Cookies.Append(CookieName, auth.StartChallenge(service), new CookieOptions { Path = "/", HttpOnly = true });
			return Results.Json(new { responseStatus = new { type = "MFA_REQUIRED" }, customerMfaInfo = new { mfaLastMethodUsed = settings.MfaMethod } });
		});

		app.MapPost("/mobile/api/mfa/verifyCode", (HttpContext context, VerifyRequest body, AuthState auth) =>
		{
			if (!TryReadService(context, out _))
			{
				return Results.Json(new { error = "invalid_request" }, statusCode: StatusCodes.Status400BadRequest);
			}

			return auth.Verify(context.Request.Cookies[CookieName], body.MfaVerificationCode) is { } ticket
				? Results.Json(new { responseStatus = new { type = "SUCCESSFUL" }, serviceTicketId = ticket })
				: Status("INVALID_MFA_CODE", StatusCodes.Status401Unauthorized);
		});
	}

	private static bool TryReadService(HttpContext context, out string service)
	{
		service = context.Request.Query["service"].ToString();
		return service.Length > 0 && string.Equals(context.Request.Query["clientId"], ClientId, StringComparison.Ordinal);
	}

	private static IResult Status(string type, int code) => Results.Json(new { responseStatus = new { type } }, statusCode: code);
}
