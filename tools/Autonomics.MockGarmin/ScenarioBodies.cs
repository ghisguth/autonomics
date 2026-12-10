using System.Globalization;

namespace Autonomics.MockGarmin;

/// <summary>The canned replies a <see cref="Scenario"/> can script besides a bare status.</summary>
public static class ScenarioBodies
{
	public const string Cloudflare = "cloudflare";

	public const string Error429 = "error-429";

	/// <summary>Checks a scenario's shape.</summary>
	/// <param name="scenario">The posted scenario.</param>
	/// <returns>True when the path prefix, the status or body, the times and the retry-after are valid.</returns>
	public static bool IsValid(Scenario scenario)
	{
		ArgumentNullException.ThrowIfNull(scenario);
		return !string.IsNullOrEmpty(scenario.PathPrefix)
			&& scenario.Times >= 1
			&& scenario.RetryAfterSeconds is null or >= 0
			&& scenario.Body is null or Cloudflare or Error429
			&& (scenario.Status ?? (scenario.Body is null ? 0 : 200)) is >= 100 and <= 599;
	}

	public static async Task WriteAsync(HttpContext context, Scenario scenario)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(scenario);
		var response = context.Response;
		if (scenario.RetryAfterSeconds is { } seconds)
		{
			response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
		}

		switch (scenario.Body)
		{
			case Cloudflare:
				response.StatusCode = scenario.Status ?? StatusCodes.Status403Forbidden;
				response.ContentType = "text/html";
				response.Headers.Server = "cloudflare";
				response.Headers["cf-mitigated"] = "challenge";
				await response.WriteAsync("<!DOCTYPE html><html><head><title>Just a moment...</title></head><body>Enable JavaScript and cookies to continue</body></html>", context.RequestAborted).ConfigureAwait(false);
				break;
			case Error429:
				response.StatusCode = scenario.Status ?? StatusCodes.Status200OK;
				response.ContentType = "application/json";
				await response.WriteAsync("""{"error":{"status-code":"429"}}""", context.RequestAborted).ConfigureAwait(false);
				break;
			default:
				response.StatusCode = scenario.Status!.Value;
				break;
		}
	}
}
