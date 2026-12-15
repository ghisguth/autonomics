using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.Models;
using Autonomics.Sync;
using Autonomics.Testing;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.ComponentTests;

/// <summary>The Garmin auth routes: status, login and the MFA step. The session and the sync are fakes; no test reaches Garmin.</summary>
public sealed class GarminAuthComponentTests(PostgresFixture postgres)
{
	private const string StatusPath = "/autonomics/api/auth/garmin/status";
	private const string LoginPath = "/autonomics/api/auth/garmin/login";
	private const string MfaPath = "/autonomics/api/auth/garmin/mfa";
	private const string PasswordSentinel = "PASSWORD-SENTINEL-4f1c";
	private const string CodeSentinel = "CODE-SENTINEL-9b27";
	private const string ChallengeSentinel = "CHALLENGE-SENTINEL-71ad";
	private const string ReturnedChallengeSentinel = "RETURNED-CHALLENGE-SENTINEL-c03e";
	private const string ProblemPrefix = "urn:autonomics:problem:garmin-";

	private static readonly DateTimeOffset Start = new(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
	private static readonly DateTimeOffset Expires = Start.AddMinutes(5);

	public static TheoryData<GarminAuthStatus> AllStatuses => [.. Enum.GetValues<GarminAuthStatus>()];

	public static TheoryData<string, string> InvalidBodies => new()
	{
		{ LoginPath, "{}" },
		{ LoginPath, """{"password":""}""" },
		{ LoginPath, """{"password":"   "}""" },
		{ LoginPath, $$"""{"password":"{{new string('p', 257)}}"}""" },
		{ MfaPath, """{"challengeId":"abc"}""" },
		{ MfaPath, """{"code":"123456"}""" },
		{ MfaPath, """{"challengeId":"","code":"123456"}""" },
		{ MfaPath, """{"challengeId":"abc","code":" "}""" },
		{ MfaPath, $$"""{"challengeId":"{{new string('c', 65)}}","code":"123456"}""" },
		{ MfaPath, $$"""{"challengeId":"abc","code":"{{new string('9', 65)}}"}""" },
	};

	[Theory]
	[MemberData(nameof(AllStatuses))]
	public async Task StatusShouldMapEverySessionStatusAsync(GarminAuthStatus status)
	{
		// Arrange
		var session = new RecordingGarminSession { State = new GarminSessionState(status, Start, "TokensUnreadable") };
		await using var host = Host(session, new RecordingSyncService());
		using var client = host.CreateClient();

		// Act
		using var response = await client.GetAsync(new Uri(StatusPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		var json = await ReadAsync(response);
		json["status"]!.GetValue<string>().ShouldBe(WireName(status));
		json["updatedAt"]!.GetValue<DateTimeOffset>().ShouldBe(Start);
		json["lastError"]!.GetValue<string>().ShouldBe("TokensUnreadable");
	}

	[Theory]
	[InlineData(GarminAuthStatus.Connected, null, 200, null, 1)]
	[InlineData(GarminAuthStatus.MfaPending, null, 200, null, 0)]
	[InlineData(GarminAuthStatus.NotConfigured, null, 409, "not-configured", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.InvalidCredentials, 422, "invalid-credentials", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.AlreadyConnected, 409, "already-connected", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.MfaRejected, 422, "mfa-rejected", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.MfaExpired, 410, "mfa-expired", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.RateLimited, 429, "rate-limited", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.Blocked, 502, "blocked", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.Outage, 502, "outage", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.Rejected, 502, "rejected", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.Unexpected, 502, "unexpected", 0)]
	public async Task LoginOutcomeShouldMapToStatusAndProblemTypeAsync(GarminAuthStatus status, GarminAuthFailure? failure, int httpStatus, string? problem, int catchUps)
	{
		// Arrange
		var session = new RecordingGarminSession { Outcome = Outcome(status, failure) };
		var sync = new RecordingSyncService();
		await using var host = Host(session, sync);
		using var client = host.CreateClient();

		// Act
		using var response = await PostAsync(client, LoginPath, $$"""{"password":"{{PasswordSentinel}}"}""");

		// Assert
		await AssertOutcomeAsync(response, status, httpStatus, problem);
		session.Passwords.ShouldBe([PasswordSentinel]);
		sync.Triggers.ShouldBe(Enumerable.Repeat(SyncTrigger.CatchUp, catchUps));
		sync.Cancellable.ShouldAllBe(c => !c);
	}

	[Theory]
	[InlineData(GarminAuthStatus.Connected, null, 200, null, 1)]
	[InlineData(GarminAuthStatus.MfaPending, null, 200, null, 0)]
	[InlineData(GarminAuthStatus.NotConfigured, null, 409, "not-configured", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.InvalidCredentials, 422, "invalid-credentials", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.AlreadyConnected, 409, "already-connected", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.MfaRejected, 422, "mfa-rejected", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.MfaExpired, 410, "mfa-expired", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.RateLimited, 429, "rate-limited", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.Blocked, 502, "blocked", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.Outage, 502, "outage", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.Rejected, 502, "rejected", 0)]
	[InlineData(GarminAuthStatus.Failed, GarminAuthFailure.Unexpected, 502, "unexpected", 0)]
	public async Task MfaOutcomeShouldMapToStatusAndProblemTypeAsync(GarminAuthStatus status, GarminAuthFailure? failure, int httpStatus, string? problem, int catchUps)
	{
		// Arrange
		var session = new RecordingGarminSession { Outcome = Outcome(status, failure) };
		var sync = new RecordingSyncService();
		await using var host = Host(session, sync);
		using var client = host.CreateClient();

		// Act
		using var response = await PostAsync(client, MfaPath, $$"""{"challengeId":"{{ChallengeSentinel}}","code":"{{CodeSentinel}}"}""");

		// Assert
		await AssertOutcomeAsync(response, status, httpStatus, problem);
		session.Verifies.ShouldBe([(ChallengeSentinel, CodeSentinel)]);
		sync.Triggers.ShouldBe(Enumerable.Repeat(SyncTrigger.CatchUp, catchUps));
		sync.Cancellable.ShouldAllBe(c => !c);
	}

	[Theory]
	[MemberData(nameof(InvalidBodies))]
	public async Task InvalidBodyShouldBe400WithoutCallingTheSessionAsync(string path, string body)
	{
		// Arrange
		var session = new RecordingGarminSession();
		var sync = new RecordingSyncService();
		await using var host = Host(session, sync);
		using var client = host.CreateClient();

		// Act
		using var response = await PostAsync(client, path, body);

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		text.ShouldNotContain("ppppppppp");
		text.ShouldNotContain("cccccccc");
		text.ShouldNotContain("99999999");
		session.Passwords.ShouldBeEmpty();
		session.Verifies.ShouldBeEmpty();
		sync.Triggers.ShouldBeEmpty();
	}

	[Fact]
	public async Task WithoutDatabaseShouldBe503Async()
	{
		// Arrange
		await using var factory = AutonomicsWebApplicationFactory.WithoutDatabase();
		using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		// Act
		using var status = await client.GetAsync(new Uri(StatusPath, UriKind.Relative), TestContext.Current.CancellationToken);
		using var login = await PostAsync(client, LoginPath, $$"""{"password":"{{PasswordSentinel}}"}""");
		using var mfa = await PostAsync(client, MfaPath, $$"""{"challengeId":"{{ChallengeSentinel}}","code":"{{CodeSentinel}}"}""");

		// Assert
		status.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		login.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
		mfa.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
	}

	[Fact]
	public async Task CatchUpStartFailureShouldStillAnswerConnectedAsync()
	{
		// Arrange
		var session = new RecordingGarminSession();
		var sync = new RecordingSyncService { Result = () => throw new InvalidOperationException("START-FAILURE-SENTINEL") };
		using var logs = new ListLoggerProvider();
		await using var host = Host(session, sync, logs);
		using var client = host.CreateClient();

		// Act
		using var response = await PostAsync(client, LoginPath, $$"""{"password":"{{PasswordSentinel}}"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["status"]!.GetValue<string>().ShouldBe("connected");
		sync.Triggers.ShouldBe([SyncTrigger.CatchUp]);
		var warning = logs.Lines.Where(line => line.StartsWith("Warning Autonomics.Controllers.GarminAuthController", StringComparison.Ordinal)).ShouldHaveSingleItem();
		warning.ShouldContain(nameof(InvalidOperationException));
		logs.Lines.ShouldNotContain(line => line.Contains("START-FAILURE-SENTINEL", StringComparison.Ordinal));
		logs.StateAndScopes.ShouldNotContain(value => value.Contains("START-FAILURE-SENTINEL", StringComparison.Ordinal));
	}

	[Fact]
	public async Task SecretsShouldNeverReachResponsesLogsOrTracesAsync()
	{
		// Arrange
		var session = new RecordingGarminSession();
		var sync = new RecordingSyncService();
		using var logs = new ListLoggerProvider();
		var tags = new List<string>();
		var activities = 0;
		using var listener = new ActivityListener
		{
			ShouldListenTo = source => source.Name == "Microsoft.AspNetCore",
			Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
			ActivityStopped = activity =>
			{
				lock (tags)
				{
					activities++;
					tags.Add(activity.DisplayName);
					tags.AddRange(activity.TagObjects.Select(t => $"{t.Key}={t.Value}"));
					tags.AddRange(activity.Baggage.Select(b => $"{b.Key}={b.Value}"));
					tags.AddRange(activity.Events.SelectMany(e => e.Tags.Select(t => $"{t.Key}={t.Value}")));
				}
			},
		};
		ActivitySource.AddActivityListener(listener);
		await using var host = Host(session, sync, logs, trace: true);
		using var client = host.CreateClient();
		var bodies = new List<string>();

		// Act
		foreach (var (status, failure) in new (GarminAuthStatus, GarminAuthFailure?)[]
		{
			(GarminAuthStatus.Connected, null),
			(GarminAuthStatus.MfaPending, null),
			(GarminAuthStatus.NotConfigured, null),
			(GarminAuthStatus.Failed, GarminAuthFailure.InvalidCredentials),
			(GarminAuthStatus.Failed, GarminAuthFailure.MfaRejected),
			(GarminAuthStatus.Failed, GarminAuthFailure.MfaExpired),
			(GarminAuthStatus.Failed, GarminAuthFailure.RateLimited),
			(GarminAuthStatus.Failed, GarminAuthFailure.Blocked),
			(GarminAuthStatus.Failed, GarminAuthFailure.Outage),
			(GarminAuthStatus.Failed, GarminAuthFailure.Rejected),
			(GarminAuthStatus.Failed, GarminAuthFailure.Unexpected),
		})
		{
			session.Outcome = Outcome(status, failure);
			using var login = await PostAsync(client, LoginPath, $$"""{"password":"{{PasswordSentinel}}"}""");
			using var mfa = await PostAsync(client, MfaPath, $$"""{"challengeId":"{{ChallengeSentinel}}","code":"{{CodeSentinel}}"}""");
			bodies.Add(await login.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
			bodies.Add(await mfa.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
		}

		foreach (var truncated in new[] { $$"""{"password":"{{PasswordSentinel}}""", $$"""{"challengeId":"{{ChallengeSentinel}}","code":"{{CodeSentinel}}""" })
		{
			using var login = await PostAsync(client, LoginPath, truncated);
			using var mfa = await PostAsync(client, MfaPath, truncated);
			login.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
			mfa.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
			bodies.Add(await login.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
			bodies.Add(await mfa.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
		}

		// Assert: the sentinels flowed (the fake saw them, the capture holds the controller's attempt lines), so their absence below means something.
		session.Passwords.ShouldContain(PasswordSentinel);
		session.Verifies.ShouldContain((ChallengeSentinel, CodeSentinel));
		logs.Lines.Count(line => line.Contains("Autonomics.Controllers.GarminAuthController", StringComparison.Ordinal)).ShouldBeGreaterThanOrEqualTo(20);
		bodies.ShouldContain(body => body.Contains(ReturnedChallengeSentinel, StringComparison.Ordinal));
		activities.ShouldBeGreaterThan(0);

		string[] secrets = [PasswordSentinel, CodeSentinel, ChallengeSentinel, ReturnedChallengeSentinel];
		foreach (var secret in secrets)
		{
			logs.Lines.ShouldNotContain(line => line.Contains(secret, StringComparison.Ordinal));
			logs.StateAndScopes.ShouldNotContain(value => value.Contains(secret, StringComparison.Ordinal));
			lock (tags)
			{
				tags.ShouldNotContain(tag => tag.Contains(secret, StringComparison.Ordinal));
			}
		}

		foreach (var secret in new[] { PasswordSentinel, CodeSentinel, ChallengeSentinel })
		{
			bodies.ShouldNotContain(body => body.Contains(secret, StringComparison.Ordinal));
		}
	}

	[Fact]
	public async Task LoginInDevelopmentShouldReachMockGarminAsync()
	{
		// Arrange
		var connection = await postgres.CreateDatabaseAsync();
		using var stub = new StubHandler();
		var configured = DevelopmentBaseUrls();
		await using var parent = new AutonomicsWebApplicationFactory(connection, new FakeTimeProvider(Start));
		await using var host = parent.WithWebHostBuilder(builder =>
		{
			// The test factory points every Garmin origin at an .invalid host; this test takes the ones the app ships for Development.
			builder.UseEnvironment("Development");
			builder.UseSetting("Garmin:BaseUrls:Sso", configured.Sso!.ToString());
			builder.UseSetting("Garmin:BaseUrls:DiAuth", configured.DiAuth!.ToString());
			builder.UseSetting("Garmin:BaseUrls:ConnectApi", configured.ConnectApi!.ToString());
			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<IGarminAuthClient>();
				services.AddSingleton<IGarminAuthClient>(sp => new GarminAuthClient(sp.GetRequiredService<GarminBaseUrls>(), () => stub, sp.GetRequiredService<TimeProvider>()));
				services.RemoveAll<ISyncService>();
				services.AddSingleton<ISyncService>(new RecordingSyncService());
			});
		});
		var origin = host.Services.GetRequiredService<GarminBaseUrls>().Sso!.GetLeftPart(UriPartial.Authority);
		origin.ShouldBe(configured.Sso!.GetLeftPart(UriPartial.Authority));
		var access = Jwts.Make("GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2", Start.ToUnixTimeSeconds(), Start.AddHours(24).ToUnixTimeSeconds());
		stub.Enqueue(origin + "/mobile/api/login", 200, """{"responseStatus":{"type":"SUCCESSFUL"},"serviceTicketId":"ST-TICKET"}""");
		stub.Enqueue(origin + "/di-oauth2-service/oauth/token", 200, $$"""{"access_token":"{{access}}","refresh_token":"REFRESH","expires_in":86400}""");
		using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		// Act
		using var response = await PostAsync(client, LoginPath, """{"password":"mock-password"}""");

		// Assert
		response.StatusCode.ShouldBe(HttpStatusCode.OK);
		(await ReadAsync(response))["status"]!.GetValue<string>().ShouldBe("connected");
		new[] { configured.Sso, configured.DiAuth, configured.ConnectApi }.ShouldAllBe(uri => uri!.Host == "localhost");
		stub.Requests.Select(r => r.Endpoint).ShouldBe([origin + "/mobile/api/login", origin + "/di-oauth2-service/oauth/token"]);
		stub.Requests.ShouldAllBe(r => r.Uri.Host == "localhost" && !r.Uri.Host.EndsWith("garmin.com", StringComparison.OrdinalIgnoreCase));
	}

	private static GarminBaseUrls DevelopmentBaseUrls()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Autonomics.slnx")))
		{
			directory = directory.Parent;
		}

		var path = Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Autonomics.slnx not found above the test binaries."), "src", "Autonomics", "appsettings.Development.json");
		var urls = JsonNode.Parse(File.ReadAllText(path))!["Garmin"]!["BaseUrls"]!;
		return new GarminBaseUrls { Sso = new Uri(urls["Sso"]!.GetValue<string>()), DiAuth = new Uri(urls["DiAuth"]!.GetValue<string>()), ConnectApi = new Uri(urls["ConnectApi"]!.GetValue<string>()) };
	}

	private static string WireName(GarminAuthStatus status) => status switch
	{
		GarminAuthStatus.NotConfigured => "notConfigured",
		GarminAuthStatus.Connected => "connected",
		GarminAuthStatus.Expired => "expired",
		GarminAuthStatus.MfaPending => "mfaPending",
		GarminAuthStatus.Failed => "failed",
		_ => throw new ArgumentOutOfRangeException(nameof(status)),
	};

	private static GarminLoginOutcome Outcome(GarminAuthStatus status, GarminAuthFailure? failure) =>
		status == GarminAuthStatus.MfaPending
			? new GarminLoginOutcome(status, ReturnedChallengeSentinel, Expires, null)
			: new GarminLoginOutcome(status, null, null, failure);

	private static async Task AssertOutcomeAsync(HttpResponseMessage response, GarminAuthStatus status, int httpStatus, string? problem)
	{
		((int)response.StatusCode).ShouldBe(httpStatus);
		var json = await ReadAsync(response);
		if (problem is null)
		{
			response.Content.Headers.ContentType!.MediaType.ShouldBe("application/json");
			json["status"]!.GetValue<string>().ShouldBe(WireName(status));
			if (status == GarminAuthStatus.MfaPending)
			{
				json["challengeId"]!.GetValue<string>().ShouldBe(ReturnedChallengeSentinel);
				json["challengeExpiresAt"]!.GetValue<DateTimeOffset>().ShouldBe(Expires);
			}
			else
			{
				json["challengeId"].ShouldBeNull();
				json["challengeExpiresAt"].ShouldBeNull();
			}

			return;
		}

		response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
		json["type"]!.GetValue<string>().ShouldBe(ProblemPrefix + problem);
		json["title"]!.GetValue<string>().ShouldNotBeNullOrWhiteSpace();
		json.ContainsKey("detail").ShouldBeFalse();
	}

	private static async Task<JsonObject> ReadAsync(HttpResponseMessage response)
	{
		var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
		json.ShouldNotBeNull();
		return json;
	}

	private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string body)
	{
		using var content = new StringContent(body, Encoding.UTF8, "application/json");
		return await client.PostAsync(new Uri(path, UriKind.Relative), content, TestContext.Current.CancellationToken);
	}

	private static GarminAuthHost Host(RecordingGarminSession session, RecordingSyncService sync, ListLoggerProvider? logs = null, bool trace = false) => new(session, sync, logs, trace);

	private sealed class GarminAuthHost : IAsyncDisposable
	{
		private readonly AutonomicsWebApplicationFactory _parent = new();
		private readonly WebApplicationFactory<Program> _child;

		public GarminAuthHost(RecordingGarminSession session, RecordingSyncService sync, ListLoggerProvider? logs, bool trace)
		{
			_child = _parent.WithWebHostBuilder(builder =>
			{
				if (trace)
				{
					builder.UseSetting("Logging:LogLevel:Default", "Trace");
				}
				else if (logs is not null)
				{
					builder.UseSetting("Logging:LogLevel:Autonomics.Controllers", "Information");
				}

				builder.ConfigureTestServices(services =>
				{
					services.RemoveAll<IGarminSession>();
					services.AddSingleton<IGarminSession>(session);
					services.RemoveAll<ISyncService>();
					services.AddSingleton<ISyncService>(sync);
					if (logs is not null)
					{
						services.AddSingleton<ILoggerProvider>(logs);
					}
				});
			});
		}

		public HttpClient CreateClient() => _child.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

		public async ValueTask DisposeAsync()
		{
			await _child.DisposeAsync();
			await _parent.DisposeAsync();
		}
	}
}
