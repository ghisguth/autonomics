using Autonomics.Console;
using Autonomics.GarminProbe.Hosting;
using Autonomics.Testing;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.GarminProbe.Tests;

public sealed class ProbeRunnerTests
{
	private const string Email = "dev@example.com";
	private const string Password = "PASSWORD-SENTINEL";
	private const string MfaCode = "MFA-SENTINEL";
	private const string Ticket = "TICKET-SENTINEL";
	private const string RefreshToken = "REFRESH-SENTINEL";
	private const string NewRefreshToken = "NEW-REFRESH-SENTINEL";
	private const string BodyMarker = "BODY-MARKER-SENTINEL";
	private const string LoginUrl = "https://sso.garmin.com/mobile/api/login";
	private const string MfaUrl = "https://sso.garmin.com/mobile/api/mfa/verifyCode";
	private const string TokenUrl = "https://diauth.garmin.com/di-oauth2-service/oauth/token";
	private const string ApiUrl = "https://connectapi.garmin.com/userprofile-service/socialProfile";
	private const string ClientId = "GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2";

	private static readonly string AccessToken = Jwts.Make(ClientId, 1000, 4600);
	private static readonly string NewAccessToken = Jwts.Make(ClientId, 2000, 9200);

	[Fact]
	public async Task LoginShouldPrintEveryStepAndGoWithoutLeakingAnythingAsync()
	{
		// Arrange
		using var stub = HappyStub();
		var terminal = new FakeTerminal(true, "yes", Email, Password);

		// Act
		var (exit, output) = await RunAsync(["login"], terminal, stub);

		// Assert
		exit.ShouldBe(0);
		var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();
		lines[0].ShouldStartWith("This contacts the real Garmin");
		lines.ShouldContain("--- garmin-probe evidence ---");
		lines.ShouldContain("probe=1 mode=login utc=2026-12-09T12:00:00Z");
		lines.Single(l => l.StartsWith("runtime=", StringComparison.Ordinal)).ShouldContain("openssl=");
		var steps = lines.Where(l => l.StartsWith("step=", StringComparison.Ordinal)).Select(l => l.Split(' ')[0]).ToList();
		steps.ShouldBe(["step=sso-login", "step=di-exchange", "step=api-get", "step=di-refresh", "step=api-get"]);
		lines.ShouldContain("step=sso-login status=200 body=json result=SUCCESSFUL server=- cf-mitigated=- ms=0");
		lines.ShouldContain($"step=di-exchange status=200 body=json result=- server=- cf-mitigated=- ms=0 client={ClientId} tried=1 keys=access_token,refresh_token access-lifetime-s=3600 refresh-lifetime-s=opaque new-refresh=yes");
		lines.ShouldContain($"step=di-refresh status=200 body=json result=- server=- cf-mitigated=- ms=0 client={ClientId} tried=1 keys=access_token,refresh_token access-lifetime-s=7200 refresh-lifetime-s=opaque new-refresh=yes");
		lines[^2].ShouldBe("verdict=GO at=api-get");
		lines[^1].ShouldBe("--- end ---");
		AssertNoSentinel(output, terminal);

		// The sentinels really flowed through the requests, so the absence above proves redaction.
		stub.Requests[0].Body.ShouldContain(Email);
		stub.Requests[0].Body.ShouldContain(Password);
		stub.Requests[1].Body.ShouldContain(Ticket);
		stub.Requests[2].Headers["Authorization"].ShouldContain(AccessToken);
		stub.Requests[3].Body.ShouldContain(RefreshToken);
		stub.Requests[4].Headers["Authorization"].ShouldContain(NewAccessToken);
	}

	[Fact]
	public async Task LoginShouldAskForTheMfaCodeAndVerifyItAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, "{\"responseStatus\":{\"type\":\"MFA_REQUIRED\"},\"customerMfaInfo\":{\"mfaLastMethodUsed\":\"sms\"}}");
		stub.Enqueue(MfaUrl, 200, $"{{\"responseStatus\":{{\"type\":\"SUCCESSFUL\"}},\"serviceTicketId\":\"{Ticket}\"}}");
		AddDiAndApi(stub);
		var terminal = new FakeTerminal(true, "yes", Email, Password, MfaCode);

		// Act
		var (exit, output) = await RunAsync(["login"], terminal, stub);

		// Assert
		exit.ShouldBe(0);
		output.ShouldContain("step=sso-login status=200 body=json result=MFA_REQUIRED");
		output.ShouldContain("step=mfa-verify status=200 body=json result=SUCCESSFUL");
		stub.Requests[1].Body.ShouldContain(MfaCode);
		stub.Requests[1].Body.ShouldContain("\"mfaMethod\":\"sms\"");
		AssertNoSentinel(output, terminal);
	}

	[Fact]
	public async Task RefreshShouldRunTheApiAndRefreshStepsFromAFileAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(ApiUrl, 200, $"{{\"displayName\":\"{BodyMarker}\"}}");
		stub.Enqueue(TokenUrl, 200, $"{{\"access_token\":\"{NewAccessToken}\"}}");
		stub.Enqueue(ApiUrl, 200, "{}");
		var path = WriteTokenFile($"{{\"di_token\":\"{AccessToken}\",\"di_refresh_token\":\"{RefreshToken}\",\"di_client_id\":\"{ClientId}\"}}");
		var terminal = new FakeTerminal(true, "yes");

		// Act
		var (exit, output) = await RunAsync(["refresh", path], terminal, stub);

		// Assert
		exit.ShouldBe(0);
		output.ShouldContain("probe=1 mode=refresh");
		var steps = output.Split('\n').Where(l => l.StartsWith("step=", StringComparison.Ordinal)).Select(l => l.Split(' ')[0]).ToList();
		steps.ShouldBe(["step=api-get", "step=di-refresh", "step=api-get"]);
		output.ShouldContain("new-refresh=no");
		output.ShouldContain("verdict=GO at=api-get");
		AssertNoSentinel(output, terminal);
		stub.Requests[1].Body.ShouldContain(RefreshToken);
	}

	[Fact]
	public async Task RefreshShouldStillRefreshWhenTheStoredAccessTokenIsRejectedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(ApiUrl, 401, "{}");
		stub.Enqueue(TokenUrl, 200, $"{{\"access_token\":\"{NewAccessToken}\"}}");
		stub.Enqueue(ApiUrl, 200, "{}");
		var path = WriteTokenFile($"{{\"di_token\":\"{AccessToken}\",\"di_refresh_token\":\"{RefreshToken}\",\"di_client_id\":\"{ClientId}\"}}");

		// Act
		var (exit, output) = await RunAsync(["refresh", path], new FakeTerminal(true, "yes"), stub);

		// Assert
		exit.ShouldBe(0);
		output.ShouldContain("step=api-get status=401");
		output.ShouldContain("verdict=GO at=api-get");
		stub.Requests.Count.ShouldBe(3);
	}

	[Fact]
	public async Task RefreshShouldReportARejectedRefreshAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(ApiUrl, 401, "{}");
		stub.Enqueue(TokenUrl, 401, "{}");
		var path = WriteTokenFile($"{{\"di_token\":\"{AccessToken}\",\"di_refresh_token\":\"{RefreshToken}\",\"di_client_id\":\"{ClientId}\"}}");

		// Act
		var (exit, output) = await RunAsync(["refresh", path], new FakeTerminal(true, "yes"), stub);

		// Assert
		exit.ShouldBe(1);
		stub.Requests.Count.ShouldBe(2);
		output.ShouldContain("verdict=REJECTED at=di-refresh");
	}

	[Fact]
	public async Task RefreshShouldStopWhenTheApiCallIsBlockedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(ApiUrl, 403, "<html></html>", "text/html");
		var path = WriteTokenFile($"{{\"di_token\":\"{AccessToken}\",\"di_refresh_token\":\"{RefreshToken}\",\"di_client_id\":\"{ClientId}\"}}");

		// Act
		var (exit, output) = await RunAsync(["refresh", path], new FakeTerminal(true, "yes"), stub);

		// Assert
		exit.ShouldBe(1);
		stub.Requests.Count.ShouldBe(1);
		output.ShouldContain("verdict=BLOCKED at=api-get");
	}

	[Fact]
	public async Task ATitleWithAnEmailShouldNeverBePrintedAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 403, $"<html><title>Account {Email} locked</title></html>", "text/html");

		// Act
		var (_, output) = await RunAsync(["login"], new FakeTerminal(true, "yes", Email, Password), stub);

		// Assert
		output.ShouldContain("title='other'");
		output.ShouldNotContain(Email);
	}

	[Fact]
	public async Task ANonInteractiveTerminalShouldExitOneWithoutAnyRequestAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		var terminal = new FakeTerminal(false, "yes", Email, Password);

		// Act
		var (exit, output) = await RunAsync(["login"], terminal, stub);

		// Assert
		exit.ShouldBe(1);
		stub.Requests.ShouldBeEmpty();
		terminal.Prompts.ShouldBeEmpty();
		output.ShouldContain("interactive terminal");
	}

	[Fact]
	public async Task ADeclinedConfirmationShouldExitOneWithoutAnyRequestAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		var terminal = new FakeTerminal(true, "no", Email, Password);

		// Act
		var (exit, _) = await RunAsync(["login"], terminal, stub);

		// Assert
		exit.ShouldBe(1);
		stub.Requests.ShouldBeEmpty();
		terminal.Prompts.Count.ShouldBe(1);
	}

	[Theory]
	[InlineData("not json")]
	[InlineData("[1]")]
	[InlineData("{\"di_token\":\"a.b.c\"}")]
	public async Task MalformedTokenJsonShouldExitOneWithoutAnyRequestAsync(string content)
	{
		// Arrange
		using var stub = new StubHandler();
		var path = WriteTokenFile(content);

		// Act
		var (exit, output) = await RunAsync(["refresh", path], new FakeTerminal(true, "yes"), stub);

		// Assert
		exit.ShouldBe(1);
		stub.Requests.ShouldBeEmpty();
		output.ShouldNotContain("--- garmin-probe evidence ---");
	}

	[Fact]
	public async Task AMissingTokenFileShouldExitOneWithoutAnyRequestAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		var path = Path.Combine(Path.GetTempPath(), "autonomics-tests", Guid.NewGuid().ToString("N") + ".json");

		// Act
		var (exit, _) = await RunAsync(["refresh", path], new FakeTerminal(true, "yes"), stub);

		// Assert
		exit.ShouldBe(1);
		stub.Requests.ShouldBeEmpty();
	}

	[Theory]
	[InlineData("")]
	[InlineData("refresh")]
	[InlineData("login extra")]
	[InlineData("--debug")]
	public async Task AnInvalidCommandLineShouldPrintUsageAndExitOneAsync(string line)
	{
		// Arrange
		using var stub = new StubHandler();
		ArgumentNullException.ThrowIfNull(line);
		var args = line.Length == 0 ? [] : line.Split(' ');

		// Act
		var (exit, output) = await RunAsync(args, new FakeTerminal(true, "yes"), stub);

		// Assert
		exit.ShouldBe(1);
		stub.Requests.ShouldBeEmpty();
		output.ShouldContain("usage: garmin-probe");
	}

	[Fact]
	public async Task AFailingFirstStepShouldStopAfterOneRequestAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, "{\"responseStatus\":{\"type\":\"INVALID_USERNAME_PASSWORD\"}}");

		// Act
		var (exit, output) = await RunAsync(["login"], new FakeTerminal(true, "yes", Email, Password), stub);

		// Assert
		exit.ShouldBe(1);
		stub.Requests.Count.ShouldBe(1);
		output.ShouldContain("verdict=CREDENTIALS at=sso-login");
		output.ShouldNotContain("step=di-exchange");
	}

	[Theory]
	[InlineData(429, "{}", "application/json", "RATE_LIMITED")]
	[InlineData(403, "<html><title>Just a moment...</title></html>", "text/html", "BLOCKED")]
	[InlineData(200, "{\"x\":1}", "application/json", "ERROR")]
	public async Task EachFailureShouldMapToItsVerdictAsync(int status, string body, string contentType, string verdict)
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, status, body, contentType);

		// Act
		var (exit, output) = await RunAsync(["login"], new FakeTerminal(true, "yes", Email, Password), stub);

		// Assert
		exit.ShouldBe(1);
		output.ShouldContain($"verdict={verdict} at=sso-login");
	}

	[Fact]
	public async Task AnHtmlChallengeShouldPrintItsTitleAndNotItsBodyAsync()
	{
		// Arrange
		using var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 403, $"<html><title>Just a moment...</title><body>{BodyMarker}</body></html>", "text/html", ("cf-mitigated", "challenge"), ("server", "cloudflare"));

		// Act
		var (_, output) = await RunAsync(["login"], new FakeTerminal(true, "yes", Email, Password), stub);

		// Assert
		output.ShouldContain("step=sso-login status=403 body=html result=- server=cloudflare cf-mitigated=challenge ms=0 title='Just a moment...'");
		output.ShouldNotContain(BodyMarker);
	}

	[Fact]
	public async Task TheHostShouldResolveTheShippedGraphAndReturnTheExitCodeAsync()
	{
		// Arrange
		var builder = ProbeHostBuilderFactory.Create(["login"]);
		using var stub = HappyStub();
		var terminal = new FakeTerminal(true, "yes", Email, Password);
		var writer = new StringWriter();
		builder.Services.AddSingleton<IProbeTerminal>(terminal);
		builder.Services.AddSingleton<HttpMessageHandler>(stub);
		builder.Services.AddSingleton<IRichConsole>(new RichConsole(writer));
		using var host = builder.Build();
		var service = host.Services.GetRequiredService<ProbeHostedService>();
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

		// Act
		await host.StartAsync(cts.Token);
		await host.WaitForShutdownAsync(cts.Token);

		// Assert
		service.ExitCode.ShouldBe(0);
		writer.ToString().ShouldContain("verdict=GO");
	}

	private static StubHandler HappyStub()
	{
		var stub = new StubHandler();
		stub.Enqueue(LoginUrl, 200, $"{{\"responseStatus\":{{\"type\":\"SUCCESSFUL\"}},\"serviceTicketId\":\"{Ticket}\"}}");
		AddDiAndApi(stub);
		return stub;
	}

	private static void AddDiAndApi(StubHandler stub)
	{
		stub.Enqueue(TokenUrl, 200, $"{{\"access_token\":\"{AccessToken}\",\"refresh_token\":\"{RefreshToken}\"}}");
		stub.Enqueue(ApiUrl, 200, $"{{\"displayName\":\"{BodyMarker}\"}}");
		stub.Enqueue(TokenUrl, 200, $"{{\"access_token\":\"{NewAccessToken}\",\"refresh_token\":\"{NewRefreshToken}\"}}");
		stub.Enqueue(ApiUrl, 200, $"{{\"displayName\":\"{BodyMarker}\"}}");
	}

	private static string WriteTokenFile(string content)
	{
		var directory = Path.Combine(Path.GetTempPath(), "autonomics-tests", "garmin-probe");
		Directory.CreateDirectory(directory);
		var path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".json");
		File.WriteAllText(path, content);
		return path;
	}

	private static void AssertNoSentinel(string output, FakeTerminal terminal)
	{
		string[] secrets = [Email, Password, MfaCode, Ticket, AccessToken, NewAccessToken, RefreshToken, NewRefreshToken, BodyMarker, "SUBJECT-SENTINEL", "Bearer", "Basic"];
		foreach (var secret in secrets)
		{
			output.ShouldNotContain(secret);
		}

		// Prompts go to the terminal, not to standard output, and name no value.
		terminal.Prompts.ShouldAllBe(p => !p.Contains(Email, StringComparison.Ordinal) && !p.Contains(Password, StringComparison.Ordinal));
	}

	private static async Task<(int Exit, string Output)> RunAsync(string[] args, FakeTerminal terminal, StubHandler stub)
	{
		var writer = new StringWriter();
		var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
		var runner = new ProbeRunner(ProbeCommandLine.Parse(args), terminal, new RichConsole(writer), stub, time);
		var exit = await runner.RunAsync(TestContext.Current.CancellationToken);
		return (exit, writer.ToString());
	}
}
