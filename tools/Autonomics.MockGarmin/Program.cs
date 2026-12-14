using Autonomics.MockGarmin;

// A local stand-in for Garmin Connect (docs/architecture/GARMIN.md §3, §6): every Connect path the client calls, served
// from the committed samples behind a Bearer-token check, with admin routes to seed tokens and script failures.
// The mobile SSO login, MFA verify and DI-OAuth2 exchange and refresh issue those tokens (M2.13).
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<MockState>();
builder.Services.AddSingleton<AuthState>();
builder.Services.AddSingleton(provider =>
{
	var configuration = provider.GetRequiredService<IConfiguration>();
	var samplesPath = configuration["MockGarmin:SamplesPath"] ?? Path.Combine(AppContext.BaseDirectory, "samples", "garmin");
	return new SampleStore(Path.GetFullPath(samplesPath), provider.GetRequiredService<TimeProvider>(), bool.TryParse(configuration["MockGarmin:VarySamples"], out var varySamples) && varySamples);
});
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
