using System;
using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

// A local stand-in for Garmin Connect (docs/architecture/GARMIN.md §6). Bootstrap: health and one daily endpoint served
// from a hand-written synthetic sample; SSO, OAuth, MFA, every daily endpoint and FIT downloads arrive with M2.
var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var samples = Path.Combine(app.Environment.ContentRootPath, "Samples");

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "mock-garmin" }));

app.MapGet("/usersummary-service/usersummary/daily/{date}", (string date) =>
{
	if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
	{
		return Results.BadRequest(new { error = "date must be yyyy-MM-dd" });
	}

	var payload = JsonNode.Parse(File.ReadAllText(Path.Combine(samples, "daily-summary.json")))!.AsObject();
	payload["calendarDate"] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	return Results.Json(payload);
});

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposes the implicit Program class to the test project (WebApplicationFactory&lt;Program&gt;).</summary>
public partial class Program;
