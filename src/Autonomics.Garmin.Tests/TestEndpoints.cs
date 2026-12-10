using Autonomics.Garmin.Auth;

namespace Autonomics.Garmin.Tests;

/// <summary>The default (real Garmin) URLs, which a stub handler answers by URL; no test ever sends a request to them.</summary>
internal static class TestEndpoints
{
	public static GarminEndpoints Default { get; } = new(new GarminBaseUrls());
}
