using System;

using Autonomics.GarminAuth;
using Autonomics.Middlewares;
using Autonomics.Options;
using Autonomics.Projections;
using Autonomics.ReadModels;
using Autonomics.ServiceDefaults;
using Autonomics.Storage;
using Autonomics.Sync;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

// A database failure at runtime answers the 503 problem every route documents, not the unhandled 500 below.
builder.Services.AddExceptionHandler<DatabaseExceptionHandler>();
builder.Services.Configure<ApiTokenOptions>(builder.Configuration.GetSection(ApiTokenOptions.Section));
builder.Services.Configure<SameOriginOptions>(builder.Configuration.GetSection(SameOriginOptions.Section));

// One NpgsqlDataSource per database, shared by EF Core and raw Npgsql; a database without a connection string is
// left out and reported as notConfigured by /api/status.
builder.Services.AddAutonomicsStorage(builder.Configuration);
AddDatabaseHealthChecks(builder);
builder.Services.AddAutonomicsProjections(builder.Configuration);
builder.Services.AddAutonomicsReadModels(builder.Configuration);

builder.Services.AddAutonomicsGarminAuth(builder.Configuration);
builder.Services.AddAutonomicsSync(builder.Configuration);

var app = builder.Build();

var forwardedHeadersOptions = new ForwardedHeadersOptions
{
	ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
};
forwardedHeadersOptions.KnownIPNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

if (app.Environment.IsDevelopment())
{
	app.UseDeveloperExceptionPage();
}
else
{
	// An unhandled exception answers a ProblemDetails 500 (status and trace id, never the message or stack trace).
	app.UseExceptionHandler();
}

// The app owns its /autonomics path base (Traefik forwards the full path, no strip-prefix). Scalar's own route
// keeps the prefix so its relative OpenAPI path resolves from the browser.
app.Use((context, next) =>
{
	var path = context.Request.Path;
	if (path.StartsWithSegments("/autonomics/swagger", StringComparison.OrdinalIgnoreCase))
	{
		return next();
	}

	if (path.StartsWithSegments("/autonomics", out var remaining))
	{
		context.Request.PathBase = "/autonomics";
		context.Request.Path = remaining;
	}

	return next();
});

app.UseHttpsRedirection();
var staticContentTypes = new FileExtensionContentTypeProvider();
staticContentTypes.Mappings[".webmanifest"] = "application/manifest+json";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = staticContentTypes, OnPrepareResponse = SetSpaCacheHeaders });
app.UseRouting();

app.UseMiddleware<ApiTokenMiddleware>();
app.UseMiddleware<SameOriginMiddleware>();

app.MapDefaultEndpoints();

app.MapOpenApi();
app.MapScalarApiReference("/autonomics/swagger", options =>
{
	options.WithOpenApiRoutePattern("../../autonomics/openapi/{documentName}.json");
});
app.MapScalarApiReference("/swagger", options =>
{
	options.WithOpenApiRoutePattern("../openapi/{documentName}.json");
});
app.MapGet("/autonomics/swagger", () => Results.Redirect("/autonomics/swagger/v1"));
app.MapGet("/swagger", () => Results.Redirect("/swagger/v1"));
app.MapControllers();

// An unknown API route is a 404 ProblemDetails, never the SPA's index.html (the more specific pattern wins over the SPA fallback).
app.MapFallback("/api/{**slug}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound));
app.MapFallbackToFile("index.html", new StaticFileOptions { OnPrepareResponse = SetSpaCacheHeaders });

await app.RunAsync().ConfigureAwait(false);

// index.html, sw.js and the manifest are revalidated every time (a 304 keeps them cheap); Vite's content-hashed
// files under assets/ and Workbox's hashed runtime never change.
static void SetSpaCacheHeaders(StaticFileResponseContext context)
{
	var fileName = context.File.Name;
	if (string.Equals(fileName, "index.html", StringComparison.OrdinalIgnoreCase)
		|| string.Equals(fileName, "sw.js", StringComparison.OrdinalIgnoreCase)
		|| string.Equals(fileName, "manifest.webmanifest", StringComparison.OrdinalIgnoreCase))
	{
		context.Context.Response.Headers.CacheControl = "no-cache";
	}
	else if (context.Context.Request.Path.StartsWithSegments("/assets", StringComparison.OrdinalIgnoreCase)
		|| (fileName.StartsWith("workbox-", StringComparison.OrdinalIgnoreCase) && fileName.EndsWith(".js", StringComparison.OrdinalIgnoreCase)))
	{
		context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
	}
}

static void AddDatabaseHealthChecks(WebApplicationBuilder builder)
{
	var checks = builder.Services.AddHealthChecks();
	var main = StorageServiceCollectionExtensions.ResolveConnectionString(builder.Configuration, StorageServiceCollectionExtensions.MainConnectionName, "AUTONOMICS_POSTGRES");
	if (main is not null)
	{
		checks.AddNpgSql(main, name: "postgres", tags: ["ready"]);
	}

	var blobs = StorageServiceCollectionExtensions.ResolveConnectionString(builder.Configuration, StorageServiceCollectionExtensions.BlobsConnectionName, "AUTONOMICS_POSTGRES_BLOBS");
	if (blobs is not null)
	{
		checks.AddNpgSql(blobs, name: "postgres-blobs", tags: ["ready"]);
	}
}

/// <summary>Exposes the implicit Program class to the component-test project (WebApplicationFactory&lt;Program&gt;).</summary>
public partial class Program;
