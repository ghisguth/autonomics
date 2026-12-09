namespace Autonomics.EndToEndTests.Infrastructure;

/// <summary>
/// The deployed app under test. <c>TEST_SERVER_URL</c> includes the path base and a trailing slash
/// (in-cluster: <c>http://autonomics.autonomics.svc.cluster.local/autonomics/</c>), so tests use relative paths
/// such as <c>api/status</c>.
/// </summary>
internal static class TestEndpoint
{
	public static Uri BaseAddress { get; } = new(
		Environment.GetEnvironmentVariable("TEST_SERVER_URL")
		?? "https://localhost:5201/autonomics/");
}
