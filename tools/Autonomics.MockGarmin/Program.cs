using Autonomics.MockGarmin;

// A local stand-in for Garmin Connect (docs/architecture/GARMIN.md §3, §6): every Connect path the client calls, served
// from the committed samples behind a Bearer-token check, with admin routes to seed tokens and script failures.
// The mobile SSO login, MFA verify and DI-OAuth2 exchange and refresh issue those tokens (M2.13).
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<MockState>();
builder.Services.AddSingleton<AuthState>();
builder.Services.AddSingleton(provider => new SampleStore(Path.GetFullPath(provider.GetRequiredService<IConfiguration>()["MockGarmin:SamplesPath"] ?? Path.Combine(AppContext.BaseDirectory, "samples", "garmin"))));
var app = builder.Build();

var seeded = app.Configuration["MockGarmin:AccessToken"];
if (!string.IsNullOrEmpty(seeded))
{
	app.Services.GetRequiredService<MockState>().AddToken(seeded);
}

app.UseMockGuards();
app.MapAdminRoutes();
app.MapSsoRoutes();
app.MapDiTokenRoutes();
app.MapConnectRoutes();

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposes the implicit Program class to the test project (WebApplicationFactory&lt;Program&gt;).</summary>
public partial class Program;
