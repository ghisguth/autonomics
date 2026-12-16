using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;
using Autonomics.Testing;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests.Connect;

/// <summary>The Connect client and its per-run session against stub handlers (made-up mock.example origins; the stub throws on any URL it was not given, so nothing leaves the process).</summary>
public sealed class GarminConnectClientTests
{
	private const string Api = "https://connectapi.mock.example";
	private const string SocialProfileUrl = Api + "/userprofile-service/socialProfile";
	private const string SummaryUrl = Api + "/usersummary-service/usersummary/daily/sample-user";
	private const string DateRangeUrl = Api + "/weight-service/weight/dateRange";
	private const string SocialProfileBody = """{"displayName":"sample-user","profileId":90000000001}""";
	private static readonly DateOnly Day = new(2026, 12, 6);

	[Theory]
	[InlineData(204, "")]
	[InlineData(200, "null")]
	[InlineData(200, "  \n")]
	public async Task EmptyBodiesShouldBeNoDataAsync(int status, string body)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, status, body);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminNoData<string>>();
		fixture.Session.Stopped.ShouldBeNull();
	}

	[Theory]
	[InlineData("{}")]
	[InlineData("[]")]
	public async Task EmptyContainersShouldBeFetchedAsync(string body)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 200, body);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBe(new GarminFetched<string>(body));
	}

	[Fact]
	public async Task FetchedJsonShouldBeTheBodyVerbatimAsync()
	{
		// Arrange
		const string body = "{ \"zeta\" :1,\n  \"alpha\":\"café\" ,\"n\": 1.50 }";
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 200, body);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBe(new GarminFetched<string>(body));
	}

	[Fact]
	public async Task ALeadingByteOrderMarkShouldBeDroppedAsync()
	{
		// Arrange
		using var handler = new LambdaHandler((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("socialProfile", StringComparison.Ordinal)
			? Text(SocialProfileBody)
			: new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([0xEF, 0xBB, 0xBF, .. "{\"a\":1}"u8.ToArray()]) }));
		using var client = new GarminConnectClient(TestEndpoints.BaseUrls, handler, GrantingSession(), new FakeTimeProvider(), TimeSpan.Zero);
		var session = Opened(await client.OpenAsync(TestContext.Current.CancellationToken));

		// Act
		var result = await session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBe(new GarminFetched<string>("{\"a\":1}"));
	}

	[Fact]
	public async Task EveryRequestShouldCarryTheBearerTokenAndTheNativeHeadersAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 200, "{}").Enqueue(Api + "/download-service/files/activity/42", 404, "{}");
		using var fixture = await OpenAsync(stub);

		// Act
		await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		await fixture.Session.DownloadOriginalAsync(42, TestContext.Current.CancellationToken);

		// Assert
		stub.Requests.Count.ShouldBe(3);
		foreach (var request in stub.Requests)
		{
			request.Method.ShouldBe("GET");
			request.Headers["Authorization"].ShouldBe("Bearer token-1");
			request.Headers["User-Agent"].ShouldBe("GCM-Android-5.23");
			request.Headers["X-Garmin-Client-Platform"].ShouldBe("Android");
		}

		stub.Requests[1].Headers["Accept"].ShouldBe("application/json");
		stub.Requests[2].Headers["Accept"].ShouldBe("*/*");
	}

	[Fact]
	public async Task OpenShouldTakeOneAccessAndSendOnlyTheSocialProfileAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SocialProfileUrl, 200, SocialProfileBody);
		var session = GrantingSession();
		using var client = NewClient(stub, session);

		// Act
		var open = await client.OpenAsync(TestContext.Current.CancellationToken);

		// Assert
		open.ShouldBeOfType<GarminConnectOpened>();
		await session.Received(1).GetAccessAsync(Arg.Any<CancellationToken>());
		stub.Requests.Select(r => r.Endpoint).ShouldBe([SocialProfileUrl]);
	}

	[Fact]
	public async Task OpenShouldPassTheSessionsRefusalOnWithoutARequestAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		var session = Substitute.For<IGarminSession>();
		session.GetAccessAsync(Arg.Any<CancellationToken>()).Returns(new GarminAccessDenied(GarminAuthStatus.Expired), new GarminAccessUnavailable("RateLimited"));
		using var client = NewClient(stub, session);

		// Act
		var denied = await client.OpenAsync(TestContext.Current.CancellationToken);
		var unavailable = await client.OpenAsync(TestContext.Current.CancellationToken);

		// Assert
		denied.ShouldBe(new GarminConnectDenied(GarminAuthStatus.Expired));
		unavailable.ShouldBe(new GarminConnectUnavailable("RateLimited"));
		stub.Requests.ShouldBeEmpty();
	}

	[Theory]
	[InlineData("""{"profileId":90000000001}""")]
	[InlineData("""{"displayName":"","profileId":90000000001}""")]
	[InlineData("""{"displayName":"   "}""")]
	[InlineData("""{"displayName":7}""")]
	[InlineData("""{"userName":"USERNAME-SENTINEL"}""")]
	[InlineData("[]")]
	public async Task ASocialProfileWithoutADisplayNameShouldFailTheOpenAsync(string body)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SocialProfileUrl, 200, body);
		using var client = NewClient(stub, GrantingSession());

		// Act
		var open = await client.OpenAsync(TestContext.Current.CancellationToken);

		// Assert
		var failed = open.ShouldBeOfType<GarminConnectFailed>();
		failed.Failure.ShouldBe(GarminFetchFailure.Unexpected);
		failed.Step.ShouldNotBeNull().Step.ShouldBe("social_profile");
		failed.RequestsSent.ShouldBe(1);
		stub.Requests.Count.ShouldBe(1);
	}

	[Fact]
	public async Task SocialProfileFailuresShouldBeClassifiedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SocialProfileUrl, 429, "{}").Enqueue(SocialProfileUrl, 503, "{}");
		using var client = NewClient(stub, GrantingSession());

		// Act
		var limited = await client.OpenAsync(TestContext.Current.CancellationToken);
		var server = await client.OpenAsync(TestContext.Current.CancellationToken);

		// Assert
		limited.ShouldBeOfType<GarminConnectFailed>().Failure.ShouldBe(GarminFetchFailure.RateLimited);
		server.ShouldBeOfType<GarminConnectFailed>().Failure.ShouldBe(GarminFetchFailure.ServerError);
	}

	[Fact]
	public async Task TheDisplayNameShouldBeEscapedInThePathAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub
			.Enqueue(SocialProfileUrl, 200, """{"displayName":"a b/c","profileId":1}""")
			.Enqueue(Api + "/usersummary-service/usersummary/daily/a%20b%2Fc", 200, "{}");
		using var client = NewClient(stub, GrantingSession());
		var session = Opened(await client.OpenAsync(TestContext.Current.CancellationToken));

		// Act
		var result = await session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetched<string>>();
		stub.Requests[1].Uri.Query.ShouldBe("?calendarDate=2026-12-06");
	}

	[Theory]
	[InlineData(429, "{}", "text/html", GarminFetchFailure.RateLimited)]
	[InlineData(403, "<html><head><title>Just a moment...</title></head></html>", "text/html", GarminFetchFailure.Blocked)]
	[InlineData(403, "<html>Forbidden</html>", "text/html", GarminFetchFailure.Blocked)]
	[InlineData(500, "<html>Internal Server Error</html>", "text/html", GarminFetchFailure.Outage)]
	[InlineData(502, "<html>Bad Gateway</html>", "text/html", GarminFetchFailure.Outage)]
	[InlineData(503, "<html>Service Unavailable</html>", "text/html", GarminFetchFailure.Outage)]
	public async Task RateLimitAndHtmlBlockShouldStopTheSessionAsync(int status, string body, string contentType, GarminFetchFailure expected)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, status, body, contentType);
		using var fixture = await OpenAsync(stub);
		var sent = stub.Requests.Count;

		// Act
		var first = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var next = await fixture.Session.GetDailyAsync("sleep", Day, TestContext.Current.CancellationToken);
		var profile = await fixture.Session.GetProfileAsync("devices", TestContext.Current.CancellationToken);
		var download = await fixture.Session.DownloadOriginalAsync(1, TestContext.Current.CancellationToken);

		// Assert
		first.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(expected);
		next.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(expected);
		profile.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(expected);
		download.ShouldBeOfType<GarminFetchFailed<byte[]>>().Failure.ShouldBe(expected);
		fixture.Session.Stopped.ShouldBe(new GarminConnectStop(expected, null));
		stub.Requests.Count.ShouldBe(sent + 1);
	}

	[Fact]
	public async Task ACloudflareMitigationHeaderShouldBlockAndStopAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 200, "{}", "application/json", ("cf-mitigated", "challenge"));
		using var fixture = await OpenAsync(stub);

		// Act
		var first = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var next = await fixture.Session.GetDailyAsync("sleep", Day, TestContext.Current.CancellationToken);

		// Assert
		first.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Blocked);
		next.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Blocked);
		fixture.Session.Stopped.ShouldBe(new GarminConnectStop(GarminFetchFailure.Blocked, null));
		stub.Requests.Count.ShouldBe(2);
	}

	[Fact]
	public async Task AnHtmlServerErrorWithACloudflareMitigationHeaderShouldStayBlockedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 503, "<html>Service Unavailable</html>", "text/html", ("cf-mitigated", "challenge"));
		using var fixture = await OpenAsync(stub);

		// Act
		var first = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		first.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Blocked);
		fixture.Session.Stopped.ShouldBe(new GarminConnectStop(GarminFetchFailure.Blocked, null));
	}

	[Theory]
	[InlineData(400, GarminFetchFailure.Rejected)]
	[InlineData(404, GarminFetchFailure.Rejected)]
	[InlineData(500, GarminFetchFailure.ServerError)]
	[InlineData(503, GarminFetchFailure.ServerError)]
	[InlineData(302, GarminFetchFailure.Unexpected)]
	public async Task OtherFailuresShouldFailOnlyThatCallAsync(int status, GarminFetchFailure expected)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, status, "{}").Enqueue(SummaryUrl, 200, "{}");
		using var fixture = await OpenAsync(stub);

		// Act
		var first = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var second = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		var failed = first.ShouldBeOfType<GarminFetchFailed<string>>();
		failed.Failure.ShouldBe(expected);
		failed.Step.ShouldNotBeNull().Step.ShouldBe("summary");
		failed.Step.Status.ShouldBe(status);
		second.ShouldBeOfType<GarminFetched<string>>();
		fixture.Session.Stopped.ShouldBeNull();
	}

	[Theory]
	[InlineData("<html><body>hello</body></html>")]
	[InlineData("{not json")]
	public async Task ASuccessThatIsNotJsonShouldBeUnexpectedAsync(string body)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 200, body, "text/plain");
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unexpected);
		fixture.Session.Stopped.ShouldBeNull();
	}

	[Fact]
	public async Task ATransportErrorShouldFailOnlyThatCallAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.EnqueueTransportFailure(SummaryUrl).Enqueue(SummaryUrl, 200, "{}");
		using var fixture = await OpenAsync(stub);

		// Act
		var first = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var second = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		var failed = first.ShouldBeOfType<GarminFetchFailed<string>>();
		failed.Failure.ShouldBe(GarminFetchFailure.Transport);
		failed.Step.ShouldNotBeNull().Status.ShouldBe(0);
		second.ShouldBeOfType<GarminFetched<string>>();
		fixture.Session.Stopped.ShouldBeNull();
	}

	[Fact]
	public async Task ATimeoutShouldBeATransportFailureAsync()
	{
		// Arrange
		using var handler = new LambdaHandler((request, _) => request.RequestUri!.AbsolutePath.EndsWith("socialProfile", StringComparison.Ordinal)
			? Task.FromResult(Text(SocialProfileBody))
			: throw new TaskCanceledException("The request timed out.", new TimeoutException()));
		using var client = new GarminConnectClient(TestEndpoints.BaseUrls, handler, GrantingSession(), new FakeTimeProvider(), TimeSpan.Zero);
		var session = Opened(await client.OpenAsync(TestContext.Current.CancellationToken));

		// Act
		var result = await session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Transport);
		session.Stopped.ShouldBeNull();
	}

	[Fact]
	public async Task ACancelledTokenShouldThrowAsync()
	{
		// Arrange
		using var handler = new LambdaHandler(async (request, token) =>
		{
			if (request.RequestUri!.AbsolutePath.EndsWith("socialProfile", StringComparison.Ordinal))
			{
				return Text(SocialProfileBody);
			}

			await Task.Delay(Timeout.Infinite, token);
			throw new InvalidOperationException("unreachable");
		});
		using var client = new GarminConnectClient(TestEndpoints.BaseUrls, handler, GrantingSession(), new FakeTimeProvider(), TimeSpan.Zero);
		var session = Opened(await client.OpenAsync(TestContext.Current.CancellationToken));
		using var cts = new CancellationTokenSource();
		await cts.CancelAsync();

		// Act
		var thrown = await Should.ThrowAsync<OperationCanceledException>(() => session.GetDailyAsync("summary", Day, cts.Token));

		// Assert
		thrown.ShouldNotBeNull();
		session.Stopped.ShouldBeNull();
	}

	[Fact]
	public async Task PrivacyProtectedSummariesShouldNotBeStoredAsync()
	{
		// Arrange
		const string masked = """{"privacyProtected":true,"totalSteps":null}""";
		using var stub = new StubHandler();
		stub
			.Enqueue(SummaryUrl, 200, masked)
			.Enqueue(SummaryUrl, 200, masked)
			.Enqueue(SummaryUrl, 200, """{"privacyProtected":false,"totalSteps":3}""")
			.Enqueue(Api + "/wellness-service/wellness/dailyStress/2026-12-06", 200, masked);
		using var fixture = await OpenAsync(stub);

		// Act
		var summary = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var statsAndBody = await fixture.Session.GetDailyAsync("stats_and_body", Day, TestContext.Current.CancellationToken);
		var notProtected = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var otherKey = await fixture.Session.GetDailyAsync("stress", Day, TestContext.Current.CancellationToken);

		// Assert
		summary.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.PrivacyProtected);
		statsAndBody.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.PrivacyProtected);
		notProtected.ShouldBeOfType<GarminFetched<string>>();
		otherKey.ShouldBeOfType<GarminFetched<string>>();
		fixture.Session.Stopped.ShouldBeNull();
		stub.Requests.Count(r => r.Endpoint.Contains("dateRange", StringComparison.Ordinal)).ShouldBe(0);
	}

	[Fact]
	public async Task StatsAndBodyShouldMergeTheTotalAverageIntoTheSummaryAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub
			.Enqueue(SummaryUrl, 200, """{"a":1,"weight":"old","b":[1,2]}""")
			.Enqueue(DateRangeUrl, 200, """{"totalAverage":{"weight":70500,"bmi":22.5},"dailyWeightSummaries":[]}""");
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("stats_and_body", Day, TestContext.Current.CancellationToken);

		// Assert
		var fetched = result.ShouldBeOfType<GarminFetched<string>>();
		JsonNode.DeepEquals(JsonNode.Parse(fetched.Value), JsonNode.Parse("""{"a":1,"weight":70500,"b":[1,2],"bmi":22.5}""")).ShouldBeTrue();
		stub.Requests[2].Uri.Query.ShouldBe("?startDate=2026-12-06&endDate=2026-12-06");
		stub.Requests[1].Uri.Query.ShouldBe("?calendarDate=2026-12-06");
	}

	[Theory]
	[InlineData(204, "")]
	[InlineData(200, "null")]
	[InlineData(200, """{"dailyWeightSummaries":[]}""")]
	[InlineData(200, """{"totalAverage":null}""")]
	[InlineData(200, """{"totalAverage":[1]}""")]
	[InlineData(200, """{"totalAverage":{}}""")]
	public async Task StatsAndBodyWithoutAnAverageShouldBeTheSummaryAsync(int status, string dateRange)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 200, """{"a":1}""").Enqueue(DateRangeUrl, status, dateRange);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("stats_and_body", Day, TestContext.Current.CancellationToken);

		// Assert
		var fetched = result.ShouldBeOfType<GarminFetched<string>>();
		JsonNode.DeepEquals(JsonNode.Parse(fetched.Value), JsonNode.Parse("""{"a":1}""")).ShouldBeTrue();
	}

	[Theory]
	[InlineData(500, "{}", GarminFetchFailure.ServerError)]
	[InlineData(200, "[]", GarminFetchFailure.Unexpected)]
	[InlineData(200, "<html></html>", GarminFetchFailure.Unexpected)]
	public async Task AFailedDateRangeShouldFailTheKeyAsync(int status, string dateRange, GarminFetchFailure expected)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 200, """{"a":1}""").Enqueue(DateRangeUrl, status, dateRange);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("stats_and_body", Day, TestContext.Current.CancellationToken);

		// Assert
		var failed = result.ShouldBeOfType<GarminFetchFailed<string>>();
		failed.Failure.ShouldBe(expected);
		failed.Step.ShouldNotBeNull().Step.ShouldBe("stats_and_body");
	}

	[Theory]
	[InlineData(204, "", "NoData")]
	[InlineData(200, "null", "NoData")]
	[InlineData(500, "{}", "ServerError")]
	[InlineData(200, """{"privacyProtected":true}""", "PrivacyProtected")]
	public async Task StatsAndBodyShouldNotAskForTheDateRangeWhenTheSummaryIsNoDataOrFailedAsync(int status, string summary, string expected)
	{
		// passes-at-base: rename-only — the rows and assertions are the pre-rename test's, which passed at BASE
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, status, summary);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("stats_and_body", Day, TestContext.Current.CancellationToken);

		// Assert
		(result is GarminNoData<string> ? "NoData" : ((GarminFetchFailed<string>)result).Failure.ToString()).ShouldBe(expected);
		stub.Requests.Count.ShouldBe(2);
		stub.Requests.ShouldNotContain(r => r.Endpoint.Contains("dateRange", StringComparison.Ordinal));
	}

	[Theory]
	[InlineData("[]")]
	[InlineData("7")]
	public async Task StatsAndBodyShouldReturnANonObjectSummaryAsItIsAsync(string summary)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 200, summary);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("stats_and_body", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetched<string>>().Value.ShouldBe(summary);
		fixture.Session.RequestsSent.ShouldBe(2);
		stub.Requests.Count.ShouldBe(2);
		stub.Requests.ShouldNotContain(r => r.Endpoint.Contains("dateRange", StringComparison.Ordinal));
		fixture.Session.Stopped.ShouldBeNull();
	}

	[Fact]
	public async Task StatsAndBodyShouldCountTheRequestsItSendsAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub
			.Enqueue(SummaryUrl, 200, """{"a":1}""")
			.Enqueue(DateRangeUrl, 200, """{"totalAverage":{"bmi":22.5}}""");
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("stats_and_body", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetched<string>>();
		fixture.Session.RequestsSent.ShouldBe(3);
		fixture.Session.RequestsSent.ShouldBe(stub.Requests.Count);
	}

	[Fact]
	public async Task StatsAndBodyShouldWaitTheRequestDelayBeforeTheDateRangeAsync()
	{
		// Arrange
		var ct = TestContext.Current.CancellationToken;
		var time = new FakeTimeProvider();
		using var stub = new StubHandler();
		stub
			.Enqueue(SocialProfileUrl, 200, SocialProfileBody)
			.Enqueue(Api + "/wellness-service/wellness/dailyStress/2026-12-06", 200, """{"s":1}""")
			.Enqueue(SummaryUrl, 200, """{"a":1}""")
			.Enqueue(DateRangeUrl, 200, """{"totalAverage":{"bmi":22.5}}""");
		using var client = new GarminConnectClient(
			TestEndpoints.BaseUrls, stub, GrantingSession(), time, TimeSpan.FromSeconds(1));
		var session = Opened(await client.OpenAsync(ct).WaitAsync(TimeSpan.FromSeconds(10), ct));

		// Act
		var stress = await session.GetDailyAsync("stress", Day, ct).WaitAsync(TimeSpan.FromSeconds(10), ct);
		var pending = session.GetDailyAsync("stats_and_body", Day, ct);

		// Poll for the summary request — a fixed real-time sleep is flaky on a loaded machine; the fake-time delay holds the dateRange meanwhile.
		var waited = 0;
		while (stub.Requests.Count < 3 && waited < 200)
		{
			await Task.Delay(TimeSpan.FromMilliseconds(50), ct);
			waited++;
		}

		stub.Requests.Count.ShouldBe(3);
		pending.IsCompleted.ShouldBeFalse();

		// Advance the fake clock in 1 ms steps, yielding real time so the session thread reaches and observes the delay; the release step is the first past the full delay.
		var steps = 0;
		while (steps < 1500 && !pending.IsCompleted)
		{
			await Task.Delay(TimeSpan.FromMilliseconds(1), ct);
			time.Advance(TimeSpan.FromMilliseconds(1));
			steps++;
		}

		var result = await pending.WaitAsync(TimeSpan.FromSeconds(10), ct);

		// Assert
		stress.ShouldBeOfType<GarminFetched<string>>();
		steps.ShouldBeGreaterThan(999);
		stub.Requests.Count.ShouldBe(4);
		stub.Requests[3].Endpoint.ShouldBe(DateRangeUrl);
		var merged = result.ShouldBeOfType<GarminFetched<string>>().Value;
		JsonNode.DeepEquals(JsonNode.Parse(merged), JsonNode.Parse("""{"a":1,"bmi":22.5}""")).ShouldBeTrue();
	}

	[Fact]
	public async Task GearWithoutAProfileIdShouldFailWithoutARequestAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub
			.Enqueue(SocialProfileUrl, 200, """{"displayName":"sample-user"}""")
			.Enqueue(Api + "/device-service/deviceregistration/devices", 200, "[]");
		using var client = NewClient(stub, GrantingSession());
		var session = Opened(await client.OpenAsync(TestContext.Current.CancellationToken));

		// Act
		var gear = await session.GetProfileAsync("gear", TestContext.Current.CancellationToken);
		var devices = await session.GetProfileAsync("devices", TestContext.Current.CancellationToken);

		// Assert
		gear.ShouldBe(new GarminFetchFailed<string>(GarminFetchFailure.Unexpected, null));
		devices.ShouldBe(new GarminFetched<string>("[]"));
		session.Stopped.ShouldBeNull();
		stub.Requests.Count.ShouldBe(2);
	}

	[Fact]
	public async Task ANonZipDownloadShouldBeUnexpectedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(Api + "/download-service/files/activity/42", 200, "this is not a zip", "application/zip");
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.DownloadOriginalAsync(42, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetchFailed<byte[]>>().Failure.ShouldBe(GarminFetchFailure.Unexpected);
		fixture.Session.Stopped.ShouldBeNull();
	}

	[Fact]
	public async Task ADownloadShouldKeepTheBytesAndAMissingFileShouldBeNoDataAsync()
	{
		// Arrange
		byte[] zip = [0x50, 0x4B, 0x03, 0x04, 0xFF, 0x00, 0xC3, 0x28, 0x80];
		using var handler = new LambdaHandler((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath switch
		{
			"/userprofile-service/socialProfile" => Text(SocialProfileBody),
			"/download-service/files/activity/42" => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) },
			_ => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{}") },
		}));
		using var client = new GarminConnectClient(TestEndpoints.BaseUrls, handler, GrantingSession(), new FakeTimeProvider(), TimeSpan.Zero);
		var session = Opened(await client.OpenAsync(TestContext.Current.CancellationToken));

		// Act
		var found = await session.DownloadOriginalAsync(42, TestContext.Current.CancellationToken);
		var missing = await session.DownloadOriginalAsync(43, TestContext.Current.CancellationToken);

		// Assert
		found.ShouldBeOfType<GarminFetched<byte[]>>().Value.ShouldBe(zip);
		missing.ShouldBeOfType<GarminNoData<byte[]>>();
		session.Stopped.ShouldBeNull();
	}

	[Fact]
	public async Task ActivitiesShouldKeepEachElementVerbatimAsync()
	{
		// Arrange
		const string body = "[ {\"activityId\" : 11,  \"name\":\"café\"} ,{\"activityId\":12} ]";
		using var stub = new StubHandler();
		stub.Enqueue(Api + "/activitylist-service/activities/search/activities", 200, body);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetActivitiesAsync(5, 100, TestContext.Current.CancellationToken);

		// Assert
		var metas = result.ShouldBeOfType<GarminFetched<IReadOnlyList<GarminActivityMeta>>>().Value;
		metas.ShouldBe([new GarminActivityMeta(11, "{\"activityId\" : 11,  \"name\":\"café\"}"), new GarminActivityMeta(12, "{\"activityId\":12}")]);
		stub.Requests[1].Uri.Query.ShouldBe("?start=5&limit=100");
	}

	[Theory]
	[InlineData(204, "")]
	[InlineData(200, "null")]
	[InlineData(200, "[]")]
	public async Task AnEmptyActivityListShouldBeFetchedEmptyAsync(int status, string body)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(Api + "/activitylist-service/activities/search/activities", status, body);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetActivitiesAsync(0, 10, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetched<IReadOnlyList<GarminActivityMeta>>>().Value.ShouldBeEmpty();
	}

	[Theory]
	[InlineData("""{"activityId":1}""")]
	[InlineData("""[{"name":"x"}]""")]
	[InlineData("""[{"activityId":"1"}]""")]
	[InlineData("""[{"activityId":1.5}]""")]
	[InlineData("[1]")]
	public async Task AMalformedActivityListShouldBeUnexpectedAndKeepTheSessionAsync(string body)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(Api + "/activitylist-service/activities/search/activities", 200, body);
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetActivitiesAsync(0, 10, TestContext.Current.CancellationToken);

		// Assert
		var failed = result.ShouldBeOfType<GarminFetchFailed<IReadOnlyList<GarminActivityMeta>>>();
		failed.Failure.ShouldBe(GarminFetchFailure.Unexpected);
		failed.Step.ShouldNotBeNull();
		fixture.Session.Stopped.ShouldBeNull();
	}

	[Fact]
	public async Task UnknownKeysAndOutOfRangeArgumentsShouldThrowWithoutARequestAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		using var fixture = await OpenAsync(stub);
		var token = TestContext.Current.CancellationToken;
		var sent = stub.Requests.Count;

		// Act and assert
		await Should.ThrowAsync<ArgumentOutOfRangeException>(() => fixture.Session.GetDailyAsync("nope", Day, token));
		await Should.ThrowAsync<ArgumentOutOfRangeException>(() => fixture.Session.GetProfileAsync("nope", token));
		await Should.ThrowAsync<ArgumentOutOfRangeException>(() => fixture.Session.GetActivitiesAsync(-1, 10, token));
		await Should.ThrowAsync<ArgumentOutOfRangeException>(() => fixture.Session.GetActivitiesAsync(0, 0, token));
		await Should.ThrowAsync<ArgumentOutOfRangeException>(() => fixture.Session.GetActivitiesAsync(0, 1001, token));
		stub.Requests.Count.ShouldBe(sent);
	}

	[Fact]
	public async Task AnUnauthorizedCallShouldRefreshOnceAndRetryAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 401, "{}").Enqueue(SummaryUrl, 200, """{"ok":true}""").Enqueue(Api + "/wellness-service/wellness/dailyStress/2026-12-06", 401, "{}");
		var access = GrantingSession();
		using var fixture = await OpenAsync(stub, access);

		// Act
		var refreshed = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var again = await fixture.Session.GetDailyAsync("stress", Day, TestContext.Current.CancellationToken);
		var after = await fixture.Session.GetDailyAsync("sleep", Day, TestContext.Current.CancellationToken);

		// Assert
		refreshed.ShouldBe(new GarminFetched<string>("""{"ok":true}"""));
		again.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		after.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		await access.Received(1).RefreshRejectedAsync("token-1", Arg.Any<CancellationToken>());
		stub.Requests[1].Headers["Authorization"].ShouldBe("Bearer token-1");
		stub.Requests[2].Headers["Authorization"].ShouldBe("Bearer token-2");
		stub.Requests[3].Headers["Authorization"].ShouldBe("Bearer token-2");
		stub.Requests.Count.ShouldBe(4);
		fixture.Session.Stopped.ShouldBe(new GarminConnectStop(GarminFetchFailure.Unauthorized, null));
	}

	[Fact]
	public async Task ARequestResentAfterTheForcedRefreshShouldCountEachSendAsync()
	{
		// passes-at-base: the 401 re-send counts twice; the increment stays inside the retry loop
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 401, "{}").Enqueue(SummaryUrl, 200, """{"ok":true}""");
		using var fixture = await OpenAsync(stub);

		// Act
		var result = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBe(new GarminFetched<string>("""{"ok":true}"""));
		fixture.Session.RequestsSent.ShouldBe(3);
		fixture.Session.RequestsSent.ShouldBe(stub.Requests.Count);
	}

	[Fact]
	public async Task ARetryThatIsUnauthorizedAgainShouldStopAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 401, "{}").Enqueue(SummaryUrl, 401, "{}");
		var access = GrantingSession();
		using var fixture = await OpenAsync(stub, access);

		// Act
		var result = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var next = await fixture.Session.GetDailyAsync("sleep", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		next.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		await access.Received(1).RefreshRejectedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
		stub.Requests.Count.ShouldBe(3);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task AForcedRefreshThatIsRefusedShouldStopWithThatAccessAsync(bool unavailable)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SummaryUrl, 401, "{}");
		GarminAccess answer = unavailable ? new GarminAccessUnavailable("TokenSaveFailed") : new GarminAccessDenied(GarminAuthStatus.Expired);
		var access = GrantingSession();
		access.RefreshRejectedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(answer);
		using var fixture = await OpenAsync(stub, access);

		// Act
		var result = await fixture.Session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var next = await fixture.Session.GetDailyAsync("sleep", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		next.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		fixture.Session.Stopped.ShouldBe(new GarminConnectStop(GarminFetchFailure.Unauthorized, answer));
		stub.Requests.Count.ShouldBe(2);
	}

	[Fact]
	public async Task SocialProfileRefreshShouldUseTheRunsOneRefreshAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub
			.Enqueue(SocialProfileUrl, 401, "{}")
			.Enqueue(SocialProfileUrl, 200, SocialProfileBody)
			.Enqueue(SummaryUrl, 401, "{}");
		var access = GrantingSession();
		using var client = NewClient(stub, access);

		// Act
		var session = Opened(await client.OpenAsync(TestContext.Current.CancellationToken));
		var result = await session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);

		// Assert
		result.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		await access.Received(1).RefreshRejectedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
		session.Stopped.ShouldNotBeNull().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		stub.Requests.Count.ShouldBe(3);
		stub.Requests[1].Headers["Authorization"].ShouldBe("Bearer token-2");
		stub.Requests[2].Headers["Authorization"].ShouldBe("Bearer token-2");
	}

	[Theory]
	[InlineData("RateLimited")]
	[InlineData("Blocked")]
	[InlineData("TokenRefreshTransient")]
	public async Task AnUnauthorizedSocialProfileWhoseRefreshIsUnavailableShouldCarryTheAnswerAsync(string reason)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SocialProfileUrl, 401, "{}");
		var answer = new GarminAccessUnavailable(reason);
		var access = GrantingSession();
		access.RefreshRejectedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(answer);
		using var client = NewClient(stub, access);

		// Act
		var open = await client.OpenAsync(TestContext.Current.CancellationToken);

		// Assert
		var failed = open.ShouldBeOfType<GarminConnectFailed>();
		failed.Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		failed.Refresh.ShouldBe(answer);
		failed.RequestsSent.ShouldBe(1);
	}

	[Fact]
	public async Task AnUnauthorizedSocialProfileThatCannotBeRefreshedShouldFailTheOpenAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(SocialProfileUrl, 401, "{}");
		var access = GrantingSession();
		access.RefreshRejectedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new GarminAccessDenied(GarminAuthStatus.Expired));
		using var client = NewClient(stub, access);

		// Act
		var open = await client.OpenAsync(TestContext.Current.CancellationToken);

		// Assert
		open.ShouldBeOfType<GarminConnectFailed>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
	}

	[Fact]
	public async Task ResultsShouldNeverPrintSecretsAsync()
	{
		// Arrange
		const string token = "TOKEN-SENTINEL";
		const string name = "NAME-SENTINEL";
		const string body = """{"secret":"BODY-SENTINEL"}""";
		using var stub = new StubHandler();
		stub
			.Enqueue(SocialProfileUrl, 200, """{"displayName":"NAME-SENTINEL","profileId":90000000999}""")
			.Enqueue(Api + "/usersummary-service/usersummary/daily/NAME-SENTINEL", 200, body)
			.Enqueue(Api + "/gear-service/gear/filterGear", 200, body)
			.Enqueue(Api + "/usersummary-service/usersummary/daily/NAME-SENTINEL", 500, body)
			.Enqueue(Api + "/activitylist-service/activities/search/activities", 200, """[{"activityId":5,"secret":"BODY-SENTINEL"}]""")
			.Enqueue(Api + "/download-service/files/activity/5", 429, body);
		var access = Substitute.For<IGarminSession>();
		access.GetAccessAsync(Arg.Any<CancellationToken>()).Returns(new GarminAccessGranted(token));
		using var client = NewClient(stub, access);
		var open = await client.OpenAsync(TestContext.Current.CancellationToken);
		var session = Opened(open);

		// Act
		var daily = await session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var gear = await session.GetProfileAsync("gear", TestContext.Current.CancellationToken);
		var failed = await session.GetDailyAsync("summary", Day, TestContext.Current.CancellationToken);
		var list = await session.GetActivitiesAsync(0, 10, TestContext.Current.CancellationToken);
		var download = await session.DownloadOriginalAsync(5, TestContext.Current.CancellationToken);

		// Assert: every sentinel flowed through the client first, so its absence below means something.
		stub.Requests.ShouldAllBe(r => r.Headers["Authorization"] == "Bearer " + token);
		stub.Requests[1].Endpoint.ShouldContain(name);
		stub.Requests[2].Uri.Query.ShouldContain("90000000999");
		daily.ShouldBeOfType<GarminFetched<string>>().Value.ShouldContain("BODY-SENTINEL");
		gear.ShouldBeOfType<GarminFetched<string>>().Value.ShouldContain("BODY-SENTINEL");
		list.ShouldBeOfType<GarminFetched<IReadOnlyList<GarminActivityMeta>>>().Value[0].Json.ShouldContain("BODY-SENTINEL");
		var surfaces = new object?[] { open, session, daily, gear, failed, list, download, session.Stopped, ((GarminFetched<IReadOnlyList<GarminActivityMeta>>)list).Value[0] };
		foreach (var text in surfaces.Select(s => s?.ToString() ?? string.Empty))
		{
			text.ShouldNotContain("SENTINEL");
			text.ShouldNotContain("90000000999");
		}

		session.Stopped.ShouldNotBeNull().Failure.ShouldBe(GarminFetchFailure.RateLimited);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("/relative")]
	[InlineData("ftp://connectapi.mock.example")]
	public void AMissingOrNonHttpConnectOriginShouldBeRefused(string? origin)
	{
		// Arrange
		using var stub = new StubHandler();
		var urls = new GarminBaseUrls { Sso = new Uri("https://sso.mock.example"), DiAuth = new Uri("https://diauth.mock.example"), ConnectApi = origin is null ? null : new Uri(origin, UriKind.RelativeOrAbsolute) };

		// Act
		var thrown = Should.Throw<ArgumentException>(() => new GarminConnectClient(urls, stub, GrantingSession(), new FakeTimeProvider(), TimeSpan.Zero));

		// Assert
		thrown.Message.ShouldContain("ConnectApi");
	}

	private static GarminConnectClient NewClient(StubHandler stub, IGarminSession session) => new(TestEndpoints.BaseUrls, stub, session, new FakeTimeProvider(), TimeSpan.Zero);

	private static IGarminSession GrantingSession()
	{
		var session = Substitute.For<IGarminSession>();
		session.GetAccessAsync(Arg.Any<CancellationToken>()).Returns(new GarminAccessGranted("token-1"));
		session.RefreshRejectedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new GarminAccessGranted("token-2"));
		return session;
	}

	private static HttpResponseMessage Text(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

	private static IGarminConnectSession Opened(GarminConnectOpen open) => open.ShouldBeOfType<GarminConnectOpened>().Session;

	private static async Task<OpenedFixture> OpenAsync(StubHandler stub, IGarminSession? access = null)
	{
		stub.Enqueue(SocialProfileUrl, 200, SocialProfileBody);
		var client = NewClient(stub, access ?? GrantingSession());
		var open = await client.OpenAsync(TestContext.Current.CancellationToken);
		return new OpenedFixture(client, Opened(open));
	}

	private sealed class OpenedFixture(GarminConnectClient client, IGarminConnectSession session) : IDisposable
	{
		public IGarminConnectSession Session { get; } = session;

		public void Dispose() => client.Dispose();
	}
}
