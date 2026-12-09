namespace Autonomics.EndToEndTests.Smoke;

public sealed class DeploymentSmokeTests
{
	[Fact]
	public async Task ProbesShouldBeHealthyAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		using var livez = await client.GetWithRetryAsync("livez", token);
		livez.StatusCode.ShouldBe(HttpStatusCode.OK);

		using var readyz = await client.GetWithRetryAsync("readyz", token);
		readyz.StatusCode.ShouldBe(HttpStatusCode.OK);
	}

	[Fact]
	public async Task StatusShouldReportBothDatabasesReachableAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		using var response = await client.GetWithRetryAsync("api/status", token);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonObject>(token);
		body.ShouldNotBeNull();
		body["application"]!.GetValue<string>().ShouldBe("Autonomics");
		body["database"]!.GetValue<string>().ShouldBe("reachable");
		body["blobDatabase"]!.GetValue<string>().ShouldBe("reachable");
	}

	[Fact]
	public async Task SpaShouldBeServedUnderThePathBaseAsync()
	{
		using var client = E2EHttpClient.Create();
		var token = TestContext.Current.CancellationToken;

		using var response = await client.GetWithRetryAsync(string.Empty, token);

		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var html = await response.Content.ReadAsStringAsync(token);
		html.ShouldContain("<div id=\"root\">");
		html.ShouldContain("/autonomics/assets/");
	}
}
