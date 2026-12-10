using System.Globalization;
using System.Net.Http.Headers;

namespace Autonomics.MockGarmin;

/// <summary>The mock's pipeline and routes: guards, admin routes and the Connect routes.</summary>
public static class MockEndpoints
{
	private const string DateFormat = "yyyy-MM-dd";

	/// <summary>Scripted failures first, then the token check; <c>/health</c> and <c>/mock/**</c> are exempt from both.</summary>
	public static void UseMockGuards(this WebApplication app)
	{
		ArgumentNullException.ThrowIfNull(app);
		app.Use(async (context, next) =>
		{
			var path = context.Request.Path;
			if (path == "/health" || path == "/mock" || path.StartsWithSegments("/mock", StringComparison.Ordinal))
			{
				await next(context).ConfigureAwait(false);
				return;
			}

			var state = context.RequestServices.GetRequiredService<MockState>();
			var scenario = state.TakeScenario(path.Value ?? string.Empty);
			if (scenario is not null)
			{
				context.Response.StatusCode = scenario.Status;
				if (scenario.RetryAfterSeconds is { } seconds)
				{
					context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
				}

				return;
			}

			if (IsLoginPath(path))
			{
				await next(context).ConfigureAwait(false);
				return;
			}

			if (AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization, out var header)
				&& header is { Scheme: "Bearer", Parameter: { } token }
				&& state.IsValid(token))
			{
				await next(context).ConfigureAwait(false);
				return;
			}

			context.Response.StatusCode = StatusCodes.Status401Unauthorized;
		});
	}

	public static void MapAdminRoutes(this WebApplication app)
	{
		ArgumentNullException.ThrowIfNull(app);
		app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "mock-garmin" }));

		app.MapPost("/mock/tokens", (TokenRequest request, MockState state) =>
		{
			if (string.IsNullOrWhiteSpace(request.AccessToken))
			{
				return Results.BadRequest(new { error = "accessToken is required" });
			}

			state.AddToken(request.AccessToken, request.ExpiresAt);
			return Results.NoContent();
		});
		app.MapDelete("/mock/tokens/{token}", (string token, MockState state) => state.RemoveToken(token) ? Results.NoContent() : Results.NotFound());

		app.MapPost("/mock/scenarios", (Scenario scenario, MockState state) =>
		{
			if (string.IsNullOrEmpty(scenario.PathPrefix) || scenario.Status is < 100 or > 599 || scenario.Times < 1 || scenario.RetryAfterSeconds is < 0)
			{
				return Results.BadRequest(new { error = "pathPrefix, status 100-599, times >= 1 and retryAfterSeconds >= 0 are required" });
			}

			state.AddScenario(scenario);
			return Results.NoContent();
		});
		app.MapPut("/mock/auth", (AuthPatch patch, AuthState auth) =>
		{
			if (!patch.IsValid)
			{
				return Results.BadRequest(new { error = "lifetimes must be positive and diClientIds a non-empty list of ids" });
			}

			auth.Update(patch);
			return Results.NoContent();
		});

		app.MapDelete("/mock/scenarios", (MockState state) =>
		{
			state.ClearScenarios();
			return Results.NoContent();
		});
	}

	public static void MapConnectRoutes(this WebApplication app)
	{
		ArgumentNullException.ThrowIfNull(app);
		foreach (var route in ConnectRoutes.All)
		{
			app.MapGet(route.Pattern, (HttpContext context, SampleStore samples) => ServeRoute(route, context, samples));
		}

		app.MapGet(ConnectRoutes.ActivityListTemplate, (HttpContext context, SampleStore samples) => ServeActivityList(context, samples));
		app.MapGet(ConnectRoutes.ActivityDownloadTemplate, (string id, SampleStore samples) =>
			long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var activityId) && samples.FindActivityZip(activityId) is { } path
				? Results.File(path, "application/zip")
				: Results.NotFound());
	}

	private static bool IsLoginPath(PathString path) => path.StartsWithSegments("/mobile/api", StringComparison.Ordinal) || path.StartsWithSegments("/di-oauth2-service", StringComparison.Ordinal);

	private static IResult ServeRoute(ConnectRoute route, HttpContext context, SampleStore samples)
	{
		if (route.File is null)
		{
			return Results.Content(route.Literal, "application/json");
		}

		var dates = new List<DateOnly>();
		foreach (var raw in PathDates(route, context).Concat(route.DateQueryNames.Select(name => (string?)context.Request.Query[name])))
		{
			if (!DateOnly.TryParseExact(raw, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
			{
				return Results.BadRequest(new { error = "dates must be yyyy-MM-dd" });
			}

			dates.Add(day);
		}

		if (dates.Count == 2 && dates[1] < dates[0])
		{
			return Results.BadRequest(new { error = "the end date is before the start date" });
		}

		var calendarDate = dates.Count == 0 ? null : dates[0].ToString(DateFormat, CultureInfo.InvariantCulture);
		return Results.Content(samples.ReadJson(route.File, calendarDate), "application/json");
	}

	private static IEnumerable<string?> PathDates(ConnectRoute route, HttpContext context)
	{
		for (var index = 0; index < route.DatePathCount; index++)
		{
			yield return context.Request.RouteValues["d" + index.ToString(CultureInfo.InvariantCulture)]?.ToString();
		}
	}

	private static IResult ServeActivityList(HttpContext context, SampleStore samples)
	{
		if (!TryQueryInt(context, "start", 0, out var start) || !TryQueryInt(context, "limit", 20, out var limit) || start < 0 || limit is < 1 or > ConnectRoutes.MaxActivityLimit)
		{
			return Results.BadRequest(new { error = $"start must be >= 0 and limit 1-{ConnectRoutes.MaxActivityLimit}" });
		}

		return Results.Json(samples.ReadActivityMetas().Skip(start).Take(limit).ToArray());
	}

	private static bool TryQueryInt(HttpContext context, string name, int fallback, out int value)
	{
		value = fallback;
		var raw = context.Request.Query[name].ToString();
		return raw.Length == 0 || int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
	}
}
