using System.Text.Json.Nodes;

using Autonomics.Garmin.Auth;
using Autonomics.Garmin.Connect;

using NSubstitute;

using Shouldly;

using Xunit;

namespace Autonomics.Garmin.Tests.Connect;

/// <summary>The Connect client against MockGarmin's Connect routes (in memory, no socket): the bodies are the committed samples and the requests are the garminconnect 0.3.3 paths.</summary>
public sealed class GarminConnectClientMockGarminTests
{
	private const string Day = "2026-12-06";

	private static readonly DateOnly SampleDay = new(2026, 12, 6);

	// Path and query of every key as garminconnect 0.3.3 requests it (garminconnect/__init__.py, the line in the comment).
	private static readonly Dictionary<string, string[]> ExpectedRequests = new()
	{
		["summary"] = ["/usersummary-service/usersummary/daily/sample-user?calendarDate=2026-12-06"], // 771
		["steps"] = ["/wellness-service/wellness/dailySummaryChart/sample-user?date=2026-12-06"], // 790
		["heart_rate"] = ["/wellness-service/wellness/dailyHeartRate/sample-user?date=2026-12-06"], // 950
		["sleep"] = ["/wellness-service/wellness/dailySleepData/sample-user?date=2026-12-06&nonSleepBufferMinutes=60"], // 1614
		["rhr_day"] = ["/userstats-service/wellness/daily/sample-user?fromDate=2026-12-06&untilDate=2026-12-06&metricId=60"], // 1639
		["body_battery"] = ["/wellness-service/wellness/bodyBattery/reports/daily?startDate=2026-12-06&endDate=2026-12-06"], // 1183
		["blood_pressure"] = ["/bloodpressure-service/bloodpressure/range/2026-12-06/2026-12-06?includeAll=True"], // 1244
		["weigh_ins"] = ["/weight-service/weight/dayview/2026-12-06?includeAll=True"], // 1139
		["max_metrics"] = ["/metrics-service/metrics/maxmet/daily/2026-12-06/2026-12-06"], // 1273
		["stats_and_body"] = ["/usersummary-service/usersummary/daily/sample-user?calendarDate=2026-12-06", "/weight-service/weight/dateRange?startDate=2026-12-06&endDate=2026-12-06"], // 979, 990
		["floors"] = ["/wellness-service/wellness/floorsChartData/daily/2026-12-06"], // 807
		["hydration"] = ["/usersummary-service/usersummary/hydration/daily/2026-12-06"], // 1458-1490
		["respiration"] = ["/wellness-service/wellness/daily/respiration/2026-12-06"], // 1458-1490
		["spo2"] = ["/wellness-service/wellness/daily/spo2/2026-12-06"], // 1458-1490
		["intensity_minutes"] = ["/wellness-service/wellness/daily/im/2026-12-06"], // 1828
		["stress"] = ["/wellness-service/wellness/dailyStress/2026-12-06"], // 1458-1490
		["hrv"] = ["/hrv-service/hrv/2026-12-06"], // 1652
		["training_readiness"] = ["/metrics-service/metrics/trainingreadiness/2026-12-06"], // 1660
		["training_status"] = ["/metrics-service/metrics/trainingstatus/aggregated/2026-12-06"], // 1458-1490
		["fitnessage"] = ["/fitnessage-service/fitnessage/2026-12-06"], // 1836
	};

	public static TheoryData<string> DailyKeys() => [.. GarminDailyEndpoints.All];

	[Theory]
	[MemberData(nameof(DailyKeys))]
	public async Task EveryDailyEndpointShouldReturnItsSampleAsync(string key)
	{
		// Arrange
		await using var fixture = await MockFixture.OpenAsync();

		// Act
		var result = await fixture.Session.GetDailyAsync(key, SampleDay, TestContext.Current.CancellationToken);

		// Assert
		var fetched = result.ShouldBeOfType<GarminFetched<string>>();
		JsonNode.DeepEquals(JsonNode.Parse(fetched.Value), JsonNode.Parse(GarminSamples.Read($"metrics/{key}/{Day}.json"))).ShouldBeTrue(key);
	}

	[Fact]
	public async Task RequestsShouldMatchGarminconnectAsync()
	{
		// Arrange
		ExpectedRequests.Keys.Order(StringComparer.Ordinal).ShouldBe(GarminDailyEndpoints.All.Order(StringComparer.Ordinal));
		await using var fixture = await MockFixture.OpenAsync();

		foreach (var key in GarminDailyEndpoints.All)
		{
			// Act
			var before = fixture.Recorder.Requests.Count;
			await fixture.Session.GetDailyAsync(key, SampleDay, TestContext.Current.CancellationToken);

			// Assert
			fixture.Recorder.Requests.Skip(before).ShouldBe(ExpectedRequests[key], key);
		}
	}

	[Fact]
	public async Task ProfilesShouldReturnTheirSamplesAsync()
	{
		// Arrange
		await using var fixture = await MockFixture.OpenAsync();

		// Act
		var results = new Dictionary<string, GarminFetch<string>>();
		foreach (var kind in GarminProfileKinds.All)
		{
			results[kind] = await fixture.Session.GetProfileAsync(kind, TestContext.Current.CancellationToken);
		}

		// Assert
		results["gear"].ShouldBe(new GarminFetched<string>("[]"));
		fixture.Recorder.Requests.ShouldContain("/gear-service/gear/filterGear?userProfilePk=90000000001");
		foreach (var kind in GarminProfileKinds.All.Where(kind => kind != GarminProfileKinds.Gear))
		{
			JsonNode.DeepEquals(JsonNode.Parse(results[kind].ShouldBeOfType<GarminFetched<string>>().Value), JsonNode.Parse(GarminSamples.Read($"metrics/{kind}.json"))).ShouldBeTrue(kind);
		}
	}

	[Fact]
	public async Task ActivityListShouldPageNewestFirstAsync()
	{
		// Arrange
		await using var fixture = await MockFixture.OpenAsync();

		// Act
		var all = Metas(await fixture.Session.GetActivitiesAsync(0, 100, TestContext.Current.CancellationToken));
		var second = Metas(await fixture.Session.GetActivitiesAsync(1, 1, TestContext.Current.CancellationToken));
		var past = Metas(await fixture.Session.GetActivitiesAsync(5, 10, TestContext.Current.CancellationToken));

		// Assert
		all.Select(m => m.ActivityId).ShouldBe([90000000011, 90000000010]);
		second.Select(m => m.ActivityId).ShouldBe([90000000010]);
		past.ShouldBeEmpty();
		foreach (var meta in all)
		{
			JsonNode.DeepEquals(JsonNode.Parse(meta.Json), JsonNode.Parse(GarminSamples.Read($"activities/{meta.ActivityId}_meta.json"))).ShouldBeTrue();
		}
	}

	[Fact]
	public async Task DownloadShouldReturnTheZipBytesAsync()
	{
		// Arrange
		await using var fixture = await MockFixture.OpenAsync();

		// Act
		var known = await fixture.Session.DownloadOriginalAsync(90000000010, TestContext.Current.CancellationToken);
		var unknown = await fixture.Session.DownloadOriginalAsync(90000000099, TestContext.Current.CancellationToken);

		// Assert
		known.ShouldBeOfType<GarminFetched<byte[]>>().Value.ShouldBe(GarminSamples.ReadBytes("activities/90000000010.zip"));
		unknown.ShouldBeOfType<GarminNoData<byte[]>>();
	}

	[Fact]
	public async Task UnauthorizedShouldRefreshOnceThenStopAsync()
	{
		// Arrange
		await using var fixture = await MockFixture.OpenAsync();
		await fixture.RevokeAsync(MockGarminAuthFactory.SeededAccessToken);

		// Act
		var refreshed = await fixture.Session.GetDailyAsync("summary", SampleDay, TestContext.Current.CancellationToken);
		await fixture.RevokeAsync(MockFixture.RefreshedToken);
		var rejected = await fixture.Session.GetDailyAsync("steps", SampleDay, TestContext.Current.CancellationToken);
		var requests = fixture.Recorder.Requests.Count;
		var stopped = await fixture.Session.GetDailyAsync("sleep", SampleDay, TestContext.Current.CancellationToken);

		// Assert
		refreshed.ShouldBeOfType<GarminFetched<string>>();
		rejected.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		stopped.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.Unauthorized);
		fixture.Recorder.Requests.Count.ShouldBe(requests);
		await fixture.Access.Received(1).RefreshRejectedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task RateLimitShouldStopTheSessionAsync()
	{
		// Arrange
		await using var fixture = await MockFixture.OpenAsync();
		await fixture.ScriptAsync(new { pathPrefix = "/usersummary-service", status = 429, retryAfterSeconds = 30 });

		// Act
		var limited = await fixture.Session.GetDailyAsync("summary", SampleDay, TestContext.Current.CancellationToken);
		var requests = fixture.Recorder.Requests.Count;
		var later = await fixture.Session.GetDailyAsync("steps", SampleDay, TestContext.Current.CancellationToken);

		// Assert
		limited.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.RateLimited);
		later.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.RateLimited);
		fixture.Recorder.Requests.Count.ShouldBe(requests);
		fixture.Session.Stopped.ShouldNotBeNull().Failure.ShouldBe(GarminFetchFailure.RateLimited);
	}

	[Fact]
	public async Task ServerErrorShouldFailOnlyThatCallAsync()
	{
		// Arrange
		await using var fixture = await MockFixture.OpenAsync();
		await fixture.ScriptAsync(new { pathPrefix = "/usersummary-service", status = 503 });

		// Act
		var failed = await fixture.Session.GetDailyAsync("summary", SampleDay, TestContext.Current.CancellationToken);
		var again = await fixture.Session.GetDailyAsync("summary", SampleDay, TestContext.Current.CancellationToken);

		// Assert
		failed.ShouldBeOfType<GarminFetchFailed<string>>().Failure.ShouldBe(GarminFetchFailure.ServerError);
		again.ShouldBeOfType<GarminFetched<string>>();
		fixture.Session.Stopped.ShouldBeNull();
	}

	private static IReadOnlyList<GarminActivityMeta> Metas(GarminFetch<IReadOnlyList<GarminActivityMeta>> fetch) => fetch.ShouldBeOfType<GarminFetched<IReadOnlyList<GarminActivityMeta>>>().Value;

	/// <summary>Records every request path and query that reaches the mock.</summary>
	private sealed class RecordingHandler(HttpMessageHandler inner) : DelegatingHandler(inner)
	{
		public List<string> Requests { get; } = [];

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Requests.Add(request.RequestUri!.PathAndQuery);
			return base.SendAsync(request, cancellationToken);
		}
	}

	/// <summary>An opened session over the in-memory mock, with a fake <see cref="IGarminSession"/> that seeds a new token on a forced refresh.</summary>
	private sealed class MockFixture : IAsyncDisposable
	{
		public const string RefreshedToken = "refreshed-access-token";

		private readonly MockGarminAuthFactory _factory;
		private readonly GarminConnectClient _client;

		private MockFixture(MockGarminAuthFactory factory, RecordingHandler recorder, IGarminSession access, GarminConnectClient client, IGarminConnectSession session)
		{
			_factory = factory;
			Recorder = recorder;
			Access = access;
			_client = client;
			Session = session;
		}

		public RecordingHandler Recorder { get; }

		public IGarminSession Access { get; }

		public IGarminConnectSession Session { get; }

		public static async Task<MockFixture> OpenAsync()
		{
			var factory = new MockGarminAuthFactory();
			var recorder = new RecordingHandler(factory.Server.CreateHandler());
			var access = Substitute.For<IGarminSession>();
			access.GetAccessAsync(Arg.Any<CancellationToken>()).Returns(new GarminAccessGranted(MockGarminAuthFactory.SeededAccessToken));
			access.RefreshRejectedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(async _ =>
			{
				using var admin = factory.CreateClient();
				using var response = await admin.PostAsJsonAsync(new Uri("/mock/tokens", UriKind.Relative), new { accessToken = RefreshedToken }, TestContext.Current.CancellationToken);
				response.EnsureSuccessStatusCode();
				return (GarminAccess)new GarminAccessGranted(RefreshedToken);
			});
			var client = new GarminConnectClient(factory.BaseUrls(), recorder, access, factory.Time, TimeSpan.Zero);
			var open = await client.OpenAsync(TestContext.Current.CancellationToken);
			return new MockFixture(factory, recorder, access, client, open.ShouldBeOfType<GarminConnectOpened>().Session);
		}

		public async Task RevokeAsync(string token)
		{
			using var admin = _factory.CreateClient();
			using var response = await admin.DeleteAsync(new Uri("/mock/tokens/" + token, UriKind.Relative), TestContext.Current.CancellationToken);
			response.EnsureSuccessStatusCode();
		}

		public async Task ScriptAsync(object scenario)
		{
			using var admin = _factory.CreateClient();
			using var response = await admin.PostAsJsonAsync(new Uri("/mock/scenarios", UriKind.Relative), scenario, TestContext.Current.CancellationToken);
			response.EnsureSuccessStatusCode();
		}

		public ValueTask DisposeAsync()
		{
			_client.Dispose();
			return _factory.DisposeAsync();
		}
	}
}
