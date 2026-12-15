using Autonomics.Garmin;
using Autonomics.Garmin.Auth;
using Autonomics.GarminAuth;
using Autonomics.Options;
using Autonomics.Storage.Entities;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Time.Testing;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.GarminAuth;

public sealed class GarminSessionServiceTests
{
	private const string Email = "dev@example.com";
	private const string PasswordSentinel = "PASSWORD-SENTINEL";
	private const string CodeSentinel = "CODE-SENTINEL";
	private const string ChallengeSentinel = "CHALLENGE-SENTINEL";
	private const string ClientId = "client-sentinel";

	private static readonly DateTimeOffset Start = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);
	private static readonly StepResult RejectedStep = new("di-refresh", StepOutcome.Rejected, 400, BodyKind.Json, "INVALID_GRANT", null, null, 1, null);

	public enum KeyRingFault
	{
		Db,
		Timeout,
		Io,
		Socket,
		AggregateDb,
		Unrelated,
	}

	public enum Scenario
	{
		LoginConnected,
		LoginMfaRequired,
		LoginFailed,
		VerifyConnected,
		VerifyRejected,
		VerifyExpired,
		RefreshRefreshed,
		RefreshRejected,
		RefreshTransient,
		RefreshWithoutAccessToken,
		EmptyRefreshToken,
		NoEmail,
	}

	public static TheoryData<GarminLoginResult> RefusedLoginResults => [
		new GarminLoginFailed(GarminAuthFailure.InvalidCredentials, RejectedStep),
		new GarminLoginFailed(GarminAuthFailure.RateLimited, RejectedStep),
		new GarminLoginMfaRequired("challenge", Start.AddMinutes(5)),
	];

	[Theory]
	[InlineData(Scenario.LoginConnected, "Connected", true, null)]
	[InlineData(Scenario.LoginMfaRequired, "MfaPending", false, null)]
	[InlineData(Scenario.LoginFailed, "Failed", false, "InvalidCredentials")]
	[InlineData(Scenario.VerifyConnected, "Connected", true, null)]
	[InlineData(Scenario.VerifyRejected, "Failed", false, "MfaRejected")]
	[InlineData(Scenario.VerifyExpired, "Failed", false, "MfaExpired")]
	[InlineData(Scenario.RefreshRefreshed, "Connected", true, null)]
	[InlineData(Scenario.RefreshRejected, "Expired", false, "Rejected")]
	[InlineData(Scenario.RefreshTransient, "Connected", true, null)]
	[InlineData(Scenario.RefreshWithoutAccessToken, "Connected", true, null)]
	[InlineData(Scenario.EmptyRefreshToken, "Expired", false, "Rejected")]
	[InlineData(Scenario.NoEmail, "Expired", false, null)]
	public async Task TransitionsShouldFollowTheStatusMachineAsync(Scenario scenario, string storedStatus, bool hasTokens, string? lastError)
	{
		// Arrange
		var fixture = new Fixture(scenario == Scenario.NoEmail ? string.Empty : Email);
		var token = TestContext.Current.CancellationToken;
		if (scenario is Scenario.RefreshRefreshed or Scenario.RefreshRejected or Scenario.RefreshTransient or Scenario.RefreshWithoutAccessToken)
		{
			fixture.SeedConnected("access-0", "refresh-0", Start.AddMinutes(1));
		}

		if (scenario == Scenario.NoEmail)
		{
			fixture.SeedRow("Expired", Start);
		}

		if (scenario == Scenario.EmptyRefreshToken)
		{
			fixture.SeedConnected("access-0", string.Empty, Start.AddMinutes(1));
		}

		// Act
		var returned = await RunAsync(fixture, scenario, token);

		// Assert
		returned.ShouldBe(ExpectedReturn(scenario));
		var row = fixture.Store.Row.ShouldNotBeNull();
		row.Status.ShouldBe(storedStatus);
		(row.AccessToken is not null).ShouldBe(hasTokens);
		(row.RefreshToken is not null).ShouldBe(hasTokens);
		(row.ClientId is not null).ShouldBe(hasTokens);
		(row.AccessExpiresAt is not null).ShouldBe(hasTokens);
		row.LastError.ShouldBe(lastError);
		if (scenario is Scenario.RefreshTransient or Scenario.RefreshWithoutAccessToken or Scenario.NoEmail)
		{
			fixture.Store.Writes.ShouldBe(0);
		}
	}

	[Fact]
	public async Task ConcurrentAccessShouldRefreshOnceAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddMinutes(1));
		fixture.Client.RefreshHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		// Act
		var first = fixture.Service.GetAccessAsync(TestContext.Current.CancellationToken);
		await fixture.Client.RefreshStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
		var second = fixture.Service.GetAccessAsync(TestContext.Current.CancellationToken);
		fixture.Client.RefreshHold.SetResult();
		var results = await Task.WhenAll(first, second);

		// Assert
		fixture.Client.RefreshRequests.ShouldBe(1);
		results.ShouldAllBe(r => r is GarminAccessGranted);
		((GarminAccessGranted)results[0]).AccessToken.ShouldBe("access-1");
		((GarminAccessGranted)results[1]).AccessToken.ShouldBe("access-1");
		fixture.Store.Row.ShouldNotBeNull().Status.ShouldBe("Connected");
	}

	[Fact]
	public async Task TransientRefreshShouldLeaveTheRowUntouchedAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddMinutes(1));
		var before = fixture.Store.Row.ShouldNotBeNull().UpdatedAt;
		fixture.Time.Advance(TimeSpan.FromSeconds(30));
		fixture.Client.RefreshOverride = new GarminRefreshTransient(GarminAuthFailure.RateLimited, RejectedStep);

		// Act
		var access = await fixture.Service.GetAccessAsync(TestContext.Current.CancellationToken);

		// Assert
		access.ShouldBe(new GarminAccessUnavailable("RateLimited"));
		fixture.Store.Row.ShouldNotBeNull().UpdatedAt.ShouldBe(before);
		fixture.Store.Writes.ShouldBe(0);
	}

	[Fact]
	public async Task RotatedSetShouldSurviveAFailedSaveAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddMinutes(1));
		fixture.Store.FailNextWrite = true;

		// Act
		var first = await fixture.Service.GetAccessAsync(TestContext.Current.CancellationToken);
		var second = await fixture.Service.GetAccessAsync(TestContext.Current.CancellationToken);

		// Assert
		first.ShouldBe(new GarminAccessUnavailable("TokenSaveFailed"));
		second.ShouldBe(new GarminAccessGranted("access-1"));
		fixture.Client.RefreshTokensSent.ShouldBe(["refresh-0"]);
		fixture.Store.Row.ShouldNotBeNull().Status.ShouldBe("Connected");
		fixture.Logger.Lines.ShouldContain(l => l.StartsWith("Error", StringComparison.Ordinal));
	}

	[Fact]
	public async Task CancelledRefreshShouldStillSaveTheRotatedSetAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddMinutes(1));
		fixture.Client.RefreshHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var cts = new CancellationTokenSource();

		// Act
		var call = fixture.Service.GetAccessAsync(cts.Token);
		await fixture.Client.RefreshStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
		await cts.CancelAsync();
		fixture.Client.RefreshHold.SetResult();
		var access = await call;

		// Assert
		access.ShouldBe(new GarminAccessGranted("access-1"));
		var (access1, refresh1) = fixture.Open(fixture.Store.Row.ShouldNotBeNull());
		access1.ShouldBe("access-1");
		refresh1.ShouldBe("refresh-1");
	}

	[Fact]
	public async Task AStatusReadShouldNotWaitOnAnInFlightRefreshAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddMinutes(1));
		fixture.Client.RefreshHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var refresh = fixture.Service.GetAccessAsync(TestContext.Current.CancellationToken);
		await fixture.Client.RefreshStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

		// Act: the refresh holds the gate across its Garmin call; the status read must answer without queueing behind it.
		var state = await fixture.Service.GetStateAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

		// Assert
		state.Status.ShouldBe(GarminAuthStatus.Connected);
		fixture.Client.RefreshHold.SetResult();
		(await refresh).ShouldBe(new GarminAccessGranted("access-1"));
	}

	[Theory]
	[MemberData(nameof(RefusedLoginResults))]
	public async Task ALoginWhileConnectedShouldBeRefusedWithoutTouchingTheRowAsync(GarminLoginResult result)
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1));
		var seeded = fixture.Snapshot();
		fixture.Client.LoginResult = result;
		var token = TestContext.Current.CancellationToken;

		// Act
		var outcome = await fixture.Service.LoginAsync(PasswordSentinel, token);
		fixture.Time.Advance(TimeSpan.FromMinutes(5));
		var state = await fixture.Service.GetStateAsync(token);

		// Assert
		outcome.ShouldBe(new GarminLoginOutcome(GarminAuthStatus.Failed, null, null, GarminAuthFailure.AlreadyConnected));
		state.Status.ShouldBe(GarminAuthStatus.Connected);
		fixture.Client.LoginCalls.ShouldBe(0);
		fixture.Store.Writes.ShouldBe(0);
		fixture.Snapshot().ShouldBe(seeded);
	}

	[Fact]
	public async Task AnMfaVerifyWhileConnectedShouldBeRefusedWithoutTouchingTheRowAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1));
		var seeded = fixture.Snapshot();
		fixture.Client.VerifyResult = new GarminLoginFailed(GarminAuthFailure.MfaExpired, RejectedStep);

		// Act
		var outcome = await fixture.Service.VerifyMfaAsync(ChallengeSentinel, CodeSentinel, TestContext.Current.CancellationToken);

		// Assert
		outcome.ShouldBe(new GarminLoginOutcome(GarminAuthStatus.Failed, null, null, GarminAuthFailure.AlreadyConnected));
		fixture.Client.VerifyCalls.ShouldBe(0);
		fixture.Store.Writes.ShouldBe(0);
		fixture.Snapshot().ShouldBe(seeded);
	}

	[Theory]
	[InlineData(GarminAuthFailure.RateLimited)]
	[InlineData(GarminAuthFailure.Blocked)]
	[InlineData(GarminAuthFailure.Outage)]
	public async Task ALoginAfterARateLimitOrBlockShouldWaitForTheCoolDownAsync(GarminAuthFailure failure)
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedRow("Expired", Start);
		fixture.Client.LoginResult = new GarminLoginFailed(failure, RejectedStep);
		var token = TestContext.Current.CancellationToken;
		(await fixture.Service.LoginAsync(PasswordSentinel, token)).Failure.ShouldBe(failure);
		fixture.Time.Advance(GarminSessionService.LoginCoolDown - TimeSpan.FromSeconds(1));

		// Act
		var inside = await fixture.Service.LoginAsync(PasswordSentinel, token);
		var insideVerify = await fixture.Service.VerifyMfaAsync(ChallengeSentinel, CodeSentinel, token);
		var callsInside = fixture.Client.LoginCalls;
		fixture.Time.Advance(TimeSpan.FromSeconds(1));
		fixture.Client.LoginResult = new GarminLoginFailed(GarminAuthFailure.InvalidCredentials, RejectedStep);
		var after = await fixture.Service.LoginAsync(PasswordSentinel, token);

		// Assert
		inside.ShouldBe(new GarminLoginOutcome(GarminAuthStatus.Failed, null, null, GarminAuthFailure.RateLimited));
		insideVerify.ShouldBe(inside);
		callsInside.ShouldBe(1);
		fixture.Client.VerifyCalls.ShouldBe(0);
		fixture.Store.Writes.ShouldBe(2);
		after.Failure.ShouldBe(GarminAuthFailure.InvalidCredentials);
		fixture.Client.LoginCalls.ShouldBe(2);
	}

	[Fact]
	public async Task InvalidCredentialsShouldNeverLockLoginsAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedRow("Expired", Start);
		fixture.Client.LoginResult = new GarminLoginFailed(GarminAuthFailure.InvalidCredentials, RejectedStep);
		var token = TestContext.Current.CancellationToken;

		// Act
		await fixture.Service.LoginAsync(PasswordSentinel, token);
		await fixture.Service.LoginAsync(PasswordSentinel, token);

		// Assert
		fixture.Client.LoginCalls.ShouldBe(2);
	}

	[Theory]
	[InlineData(KeyRingFault.Db)]
	[InlineData(KeyRingFault.Timeout)]
	[InlineData(KeyRingFault.Io)]
	[InlineData(KeyRingFault.Socket)]
	[InlineData(KeyRingFault.AggregateDb)]
	public async Task AKeyRingThatCannotLoadShouldKeepTheTokensAsync(KeyRingFault fault)
	{
		// Arrange
		var fixture = new Fixture(Email, new FlakyProvider(fault));
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1));
		var seeded = fixture.Snapshot();
		var token = TestContext.Current.CancellationToken;

		// Act
		var first = await fixture.Service.GetAccessAsync(token);
		var rowAfterFirst = fixture.Snapshot();
		var second = await fixture.Service.GetAccessAsync(token);

		// Assert
		first.ShouldBe(new GarminAccessUnavailable("KeyRingUnavailable"));
		rowAfterFirst.ShouldBe(seeded);
		fixture.Store.Writes.ShouldBe(0);
		second.ShouldBe(new GarminAccessGranted("access-0"));
		fixture.Logger.Lines.ShouldNotBeEmpty();
		fixture.Logger.Lines.ShouldAllBe(e => !e.Contains("access-0", StringComparison.Ordinal));
	}

	[Fact]
	public async Task AnUnreadableKeyWithAnUnrelatedInnerExceptionShouldStillExpireAsync()
	{
		// Arrange
		var fixture = new Fixture(Email, new FlakyProvider(KeyRingFault.Unrelated));
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1));

		// Act
		var access = await fixture.Service.GetAccessAsync(TestContext.Current.CancellationToken);

		// Assert
		access.ShouldBe(new GarminAccessDenied(GarminAuthStatus.Expired));
		fixture.Store.Row.ShouldNotBeNull().LastError.ShouldBe("TokensUnreadable");
	}

	[Fact]
	public async Task UnreadableTokensShouldExpireAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1), new EphemeralDataProtectionProvider());

		// Act
		var access = await fixture.Service.GetAccessAsync(TestContext.Current.CancellationToken);

		// Assert
		access.ShouldBe(new GarminAccessDenied(GarminAuthStatus.Expired));
		var row = fixture.Store.Row.ShouldNotBeNull();
		row.Status.ShouldBe("Expired");
		row.AccessToken.ShouldBeNull();
		row.RefreshToken.ShouldBeNull();
		row.LastError.ShouldBe("TokensUnreadable");
		fixture.Client.RefreshRequests.ShouldBe(0);
	}

	[Theory]
	[InlineData(300, "Failed", "MfaExpired")]
	[InlineData(299, "MfaPending", null)]
	public async Task StaleMfaPendingShouldReadAsFailedAsync(int ageSeconds, string expected, string? lastError)
	{
		// Arrange
		var token = TestContext.Current.CancellationToken;
		var viaState = new Fixture(Email);
		viaState.SeedRow("MfaPending", Start.AddSeconds(-ageSeconds));
		var viaAccess = new Fixture(Email);
		viaAccess.SeedRow("MfaPending", Start.AddSeconds(-ageSeconds));

		// Act
		var state = await viaState.Service.GetStateAsync(token);
		var access = await viaAccess.Service.GetAccessAsync(token);

		// Assert
		state.Status.ToString().ShouldBe(expected);
		state.LastError.ShouldBe(lastError);
		access.ShouldBe(new GarminAccessDenied(Enum.Parse<GarminAuthStatus>(expected)));
		viaState.Store.Row.ShouldNotBeNull().Status.ShouldBe(expected);
		viaAccess.Store.Row.ShouldNotBeNull().Status.ShouldBe(expected);
		viaAccess.Store.Row.LastError.ShouldBe(lastError);
	}

	[Fact]
	public async Task LoginShouldDropAPendingRotationAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddMinutes(1));
		fixture.Store.FailNextWrite = true;
		var token = TestContext.Current.CancellationToken;
		(await fixture.Service.GetAccessAsync(token)).ShouldBe(new GarminAccessUnavailable("TokenSaveFailed"));
		fixture.Store.Row.ShouldNotBeNull().Status = "Expired";
		fixture.Store.FailNextWrite = true; // The pending flush meets the failure too, so the login has to stand on its own.
		fixture.Client.LoginResult = new GarminLoginConnected(new GarminTokenSet("login-access", "login-refresh", ClientId, Start.AddHours(1)));

		// Act
		var outcome = await fixture.Service.LoginAsync(PasswordSentinel, token);
		var access = await fixture.Service.GetAccessAsync(token);

		// Assert
		outcome.Status.ShouldBe(GarminAuthStatus.Connected);
		access.ShouldBe(new GarminAccessGranted("login-access"));
		fixture.Client.RefreshRequests.ShouldBe(1);
		fixture.Open(fixture.Store.Row.ShouldNotBeNull()).access.ShouldBe("login-access");
	}

	[Fact]
	public async Task ALoginWithAFailedWriteShouldKeepTheTokensPendingAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedRow("Expired", Start);
		fixture.Store.FailNextWrite = true;
		fixture.Client.LoginResult = new GarminLoginConnected(new GarminTokenSet("login-access", "login-refresh", ClientId, Start.AddHours(1)));
		var token = TestContext.Current.CancellationToken;

		// Act
		await fixture.Service.LoginAsync(PasswordSentinel, token).ShouldThrowAsync<TestDbException>();
		var state = await fixture.Service.GetStateAsync(token);

		// Assert
		state.Status.ShouldBe(GarminAuthStatus.Connected);
		fixture.Client.LoginCalls.ShouldBe(1);
		fixture.Store.Writes.ShouldBe(1);
		var (access, refresh) = fixture.Open(fixture.Store.Row.ShouldNotBeNull());
		access.ShouldBe("login-access");
		refresh.ShouldBe("login-refresh");
		fixture.Logger.Lines.ShouldContain(l => l.StartsWith("Warning", StringComparison.Ordinal));
	}

	[Fact]
	public async Task ACancelledLoginWithAFailedWriteShouldStillKeepTheTokensPendingAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedRow("Expired", Start);
		fixture.Store.FailNextWrite = true;
		fixture.Client.LoginResult = new GarminLoginConnected(new GarminTokenSet("login-access", "login-refresh", ClientId, Start.AddHours(1)));
		using var cts = new CancellationTokenSource();
		fixture.Store.OnRead = cts.Cancel;

		// Act: the request is cancelled during the pre-login read, then Garmin's answer meets a dead database.
		await fixture.Service.LoginAsync(PasswordSentinel, cts.Token).ShouldThrowAsync<TestDbException>();
		fixture.Store.OnRead = null;
		var state = await fixture.Service.GetStateAsync(TestContext.Current.CancellationToken);

		// Assert
		state.Status.ShouldBe(GarminAuthStatus.Connected);
		fixture.Client.LoginCalls.ShouldBe(1);
		fixture.Store.Writes.ShouldBe(1);
		var (access, refresh) = fixture.Open(fixture.Store.Row.ShouldNotBeNull());
		access.ShouldBe("login-access");
		refresh.ShouldBe("login-refresh");
	}

	[Fact]
	public async Task ASecondLoginShouldPersistAPendingRotationWithoutCallingGarminAgainAsync()
	{
		// Arrange: a refresh rotated the tokens but its save failed, so the row still holds the old set.
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddMinutes(1));
		fixture.Store.FailNextWrite = true;
		var token = TestContext.Current.CancellationToken;
		(await fixture.Service.GetAccessAsync(token)).ShouldBe(new GarminAccessUnavailable("TokenSaveFailed"));

		// Act
		var outcome = await fixture.Service.LoginAsync(PasswordSentinel, token);

		// Assert
		outcome.ShouldBe(new GarminLoginOutcome(GarminAuthStatus.Failed, null, null, GarminAuthFailure.AlreadyConnected));
		fixture.Client.LoginCalls.ShouldBe(0);
		var (access, refresh) = fixture.Open(fixture.Store.Row.ShouldNotBeNull());
		access.ShouldBe("access-1");
		refresh.ShouldBe("refresh-1");
	}

	[Fact]
	public async Task MissingRowShouldReadAsExpiredAsync()
	{
		// Arrange
		var token = TestContext.Current.CancellationToken;
		var configured = new Fixture(Email);
		var unconfigured = new Fixture(string.Empty);

		// Act
		var state = await configured.Service.GetStateAsync(token);
		var access = await configured.Service.GetAccessAsync(token);
		var unconfiguredState = await unconfigured.Service.GetStateAsync(token);
		var unconfiguredAccess = await unconfigured.Service.GetAccessAsync(token);

		// Assert
		state.ShouldBe(new GarminSessionState(GarminAuthStatus.Expired, null, null));
		access.ShouldBe(new GarminAccessDenied(GarminAuthStatus.Expired));
		unconfiguredState.Status.ShouldBe(GarminAuthStatus.NotConfigured);
		unconfiguredAccess.ShouldBe(new GarminAccessDenied(GarminAuthStatus.NotConfigured));
	}

	[Fact]
	public async Task LoginWithoutEmailShouldNotCallGarminAsync()
	{
		// Arrange
		var fixture = new Fixture(string.Empty);
		var token = TestContext.Current.CancellationToken;

		// Act
		var login = await fixture.Service.LoginAsync(PasswordSentinel, token);
		var verify = await fixture.Service.VerifyMfaAsync(ChallengeSentinel, CodeSentinel, token);

		// Assert
		login.Status.ShouldBe(GarminAuthStatus.NotConfigured);
		verify.Status.ShouldBe(GarminAuthStatus.NotConfigured);
		fixture.Client.LoginCalls.ShouldBe(0);
		fixture.Client.VerifyCalls.ShouldBe(0);
		fixture.Store.Writes.ShouldBe(0);
	}

	[Fact]
	public async Task RefreshRejectedShouldRefreshEvenWhenNotDueAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1));

		// Act
		var access = await fixture.Service.RefreshRejectedAsync("access-0", TestContext.Current.CancellationToken);

		// Assert
		access.ShouldBe(new GarminAccessGranted("access-1"));
		fixture.Client.RefreshRequests.ShouldBe(1);
		fixture.Open(fixture.Store.Row.ShouldNotBeNull()).access.ShouldBe("access-1");
	}

	[Fact]
	public async Task RefreshRejectedWithAStaleTokenShouldNotRefreshAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1));

		// Act
		var access = await fixture.Service.RefreshRejectedAsync("some-older-access", TestContext.Current.CancellationToken);

		// Assert
		access.ShouldBe(new GarminAccessGranted("access-0"));
		fixture.Client.RefreshRequests.ShouldBe(0);
		fixture.Store.Writes.ShouldBe(0);
	}

	[Fact]
	public async Task ConcurrentRefreshRejectedShouldRefreshOnceAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1));
		fixture.Client.RefreshHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		// Act
		var first = fixture.Service.RefreshRejectedAsync("access-0", TestContext.Current.CancellationToken);
		await fixture.Client.RefreshStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
		var second = fixture.Service.RefreshRejectedAsync("access-0", TestContext.Current.CancellationToken);
		fixture.Client.RefreshHold.SetResult();
		var results = await Task.WhenAll(first, second);

		// Assert
		fixture.Client.RefreshRequests.ShouldBe(1);
		results.ShouldAllBe(r => r.Equals(new GarminAccessGranted("access-1")));
	}

	[Fact]
	public async Task RefreshRejectedThatIsRejectedShouldExpireAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		fixture.SeedConnected("access-0", "refresh-0", Start.AddHours(1));
		fixture.Client.RefreshOverride = new GarminRefreshRejected(RejectedStep);

		// Act
		var access = await fixture.Service.RefreshRejectedAsync("access-0", TestContext.Current.CancellationToken);

		// Assert
		access.ShouldBe(new GarminAccessDenied(GarminAuthStatus.Expired));
		var row = fixture.Store.Row.ShouldNotBeNull();
		row.Status.ShouldBe("Expired");
		row.AccessToken.ShouldBeNull();
		row.LastError.ShouldBe("Rejected");
	}

	[Fact]
	public async Task SecretsShouldNeverReachStateOrLogsAsync()
	{
		// Arrange
		var fixture = new Fixture(Email);
		var token = TestContext.Current.CancellationToken;
		fixture.Client.LoginResult = new GarminLoginMfaRequired(ChallengeSentinel, Start.AddMinutes(5));
		fixture.Client.VerifyResult = new GarminLoginConnected(new GarminTokenSet("ACCESS-SENTINEL", "REFRESH-SENTINEL", ClientId, Start.AddMinutes(1)));
		fixture.Client.RefreshOverride = new GarminRefreshRejected(RejectedStep);

		// Act
		var login = await fixture.Service.LoginAsync(PasswordSentinel, token);
		var verify = await fixture.Service.VerifyMfaAsync(login.ChallengeId!, CodeSentinel, token);
		var access = await fixture.Service.GetAccessAsync(token);
		fixture.SeedConnected("ACCESS-SENTINEL", "REFRESH-SENTINEL", Start.AddHours(1));
		var granted = await fixture.Service.GetAccessAsync(token);

		// Assert: each sentinel reached the fake client or the opened set, so its absence below means something.
		fixture.Client.SeenPasswords.ShouldBe([PasswordSentinel]);
		fixture.Client.SeenCodes.ShouldBe([CodeSentinel]);
		fixture.Client.SeenChallengeIds.ShouldBe([ChallengeSentinel]);
		fixture.Client.RefreshTokensSent.ShouldBe(["REFRESH-SENTINEL"]);
		granted.ShouldBe(new GarminAccessGranted("ACCESS-SENTINEL"));
		access.ShouldBe(new GarminAccessDenied(GarminAuthStatus.Expired));
		var row = fixture.Store.Row.ShouldNotBeNull();
		List<string> surfaces =
		[
			login.ToString(),
			verify.ToString(),
			granted.ToString(),
			row.LastError ?? string.Empty,
			row.AccessToken ?? string.Empty,
			row.RefreshToken ?? string.Empty,
			(await fixture.Service.GetStateAsync(token)).ToString(),
			.. fixture.Logger.Lines,
		];
		foreach (var surface in surfaces)
		{
			surface.ShouldNotContain(PasswordSentinel);
			surface.ShouldNotContain(CodeSentinel);
			surface.ShouldNotContain(ChallengeSentinel);
			surface.ShouldNotContain("ACCESS-SENTINEL");
			surface.ShouldNotContain("REFRESH-SENTINEL");
		}

		fixture.Logger.Lines.ShouldNotBeEmpty();
	}

	private static GarminAuthStatus ExpectedReturn(Scenario scenario) => scenario switch
	{
		Scenario.LoginConnected or Scenario.VerifyConnected => GarminAuthStatus.Connected,
		Scenario.LoginMfaRequired => GarminAuthStatus.MfaPending,
		Scenario.LoginFailed or Scenario.VerifyRejected or Scenario.VerifyExpired => GarminAuthStatus.Failed,
		Scenario.NoEmail => GarminAuthStatus.NotConfigured,
		Scenario.RefreshRefreshed or Scenario.RefreshTransient or Scenario.RefreshWithoutAccessToken => GarminAuthStatus.Connected,
		Scenario.RefreshRejected or Scenario.EmptyRefreshToken => GarminAuthStatus.Expired,
		_ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
	};

	private static GarminTokenSet NewSet(string access) => new(access, "new-refresh", ClientId, Start.AddHours(1));

	private static async Task<GarminAuthStatus> RunAsync(Fixture fixture, Scenario scenario, CancellationToken token)
	{
		var client = fixture.Client;
		switch (scenario)
		{
			case Scenario.LoginConnected:
				client.LoginResult = new GarminLoginConnected(NewSet("new-access"));
				return (await fixture.Service.LoginAsync(PasswordSentinel, token)).Status;
			case Scenario.LoginMfaRequired:
				client.LoginResult = new GarminLoginMfaRequired(ChallengeSentinel, Start.AddMinutes(5));
				return (await fixture.Service.LoginAsync(PasswordSentinel, token)).Status;
			case Scenario.LoginFailed:
				client.LoginResult = new GarminLoginFailed(GarminAuthFailure.InvalidCredentials, RejectedStep);
				return (await fixture.Service.LoginAsync(PasswordSentinel, token)).Status;
			case Scenario.VerifyConnected:
				client.VerifyResult = new GarminLoginConnected(NewSet("new-access"));
				return (await fixture.Service.VerifyMfaAsync(ChallengeSentinel, CodeSentinel, token)).Status;
			case Scenario.VerifyRejected:
				client.VerifyResult = new GarminLoginFailed(GarminAuthFailure.MfaRejected, RejectedStep);
				return (await fixture.Service.VerifyMfaAsync(ChallengeSentinel, CodeSentinel, token)).Status;
			case Scenario.VerifyExpired:
				client.VerifyResult = new GarminLoginFailed(GarminAuthFailure.MfaExpired, RejectedStep);
				return (await fixture.Service.VerifyMfaAsync(ChallengeSentinel, CodeSentinel, token)).Status;
			case Scenario.NoEmail:
				return (await fixture.Service.LoginAsync(PasswordSentinel, token)).Status;
			case Scenario.RefreshRefreshed:
			case Scenario.RefreshRejected:
			case Scenario.RefreshTransient:
			case Scenario.RefreshWithoutAccessToken:
			case Scenario.EmptyRefreshToken:
				return await RefreshAsync(fixture, scenario, token);
			default:
				throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null);
		}
	}

	private static async Task<GarminAuthStatus> RefreshAsync(Fixture fixture, Scenario scenario, CancellationToken token)
	{
		fixture.Client.ValidRefreshToken = "refresh-0";
		if (scenario == Scenario.RefreshRejected)
		{
			fixture.Client.RefreshOverride = new GarminRefreshRejected(RejectedStep);
		}
		else if (scenario == Scenario.RefreshTransient)
		{
			fixture.Client.RefreshOverride = new GarminRefreshTransient(GarminAuthFailure.RateLimited, RejectedStep);
		}
		else if (scenario == Scenario.RefreshWithoutAccessToken)
		{
			fixture.Client.RefreshOverride = new GarminRefreshTransient(GarminAuthFailure.Unexpected, RejectedStep);
		}

		var access = await fixture.Service.GetAccessAsync(token);
		return access switch
		{
			GarminAccessGranted or GarminAccessUnavailable => GarminAuthStatus.Connected,
			GarminAccessDenied denied => denied.Status,
			_ => throw new InvalidOperationException("Unknown access."),
		};
	}

	private sealed class Fixture
	{
		private readonly IDataProtectionProvider _provider;

		public Fixture(string email, IDataProtectionProvider? provider = null)
		{
			_provider = provider ?? new EphemeralDataProtectionProvider();
			Time = new FakeTimeProvider(Start);
			Client = new FakeGarminAuthClient(Time, "refresh-0");
			Logger = new ListLogger<GarminSessionService>();
			Service = new GarminSessionService(Client, Store, _provider, Microsoft.Extensions.Options.Options.Create(new GarminOptions { Email = email }), Time, Logger);
		}

		public FakeTimeProvider Time { get; }

		public FakeGarminAuthClient Client { get; }

		public FakeGarminAuthStore Store { get; } = new();

		public ListLogger<GarminSessionService> Logger { get; }

		public GarminSessionService Service { get; }

		public void SeedConnected(string access, string refresh, DateTimeOffset expires, IDataProtectionProvider? provider = null)
		{
			var protector = (provider ?? _provider).CreateProtector(GarminSessionService.TokenPurpose);
			Store.Row = new GarminAuthStateEntity
			{
				Status = "Connected",
				AccessToken = protector.Protect(access),
				RefreshToken = protector.Protect(refresh),
				ClientId = ClientId,
				AccessExpiresAt = expires,
				UpdatedAt = Start,
			};
		}

		public string Snapshot()
		{
			var row = Store.Row.ShouldNotBeNull();
			return $"{row.Status}|{row.AccessToken}|{row.RefreshToken}|{row.ClientId}|{row.AccessExpiresAt:O}|{row.LastError}|{row.UpdatedAt:O}";
		}

		public void SeedRow(string status, DateTimeOffset updatedAt) => Store.Row = new GarminAuthStateEntity { Status = status, UpdatedAt = updatedAt };

		public (string access, string refresh) Open(GarminAuthStateEntity row)
		{
			var protector = _provider.CreateProtector(GarminSessionService.TokenPurpose);
			return (protector.Unprotect(row.AccessToken!), protector.Unprotect(row.RefreshToken!));
		}
	}

	/// <summary>Opens like a real ring, except that the first Unprotect fails the way a ring load that hit a database error does.</summary>
	private sealed class FlakyProvider(KeyRingFault fault) : IDataProtectionProvider
	{
		private readonly EphemeralDataProtectionProvider _inner = new();

		public IDataProtector CreateProtector(string purpose) => new FlakyProtector(_inner.CreateProtector(purpose), fault);
	}

	private sealed class FlakyProtector(IDataProtector inner, KeyRingFault fault) : IDataProtector
	{
		private bool _failed;

		public IDataProtector CreateProtector(string purpose) => new FlakyProtector(inner.CreateProtector(purpose), fault);

		public byte[] Protect(byte[] plaintext) => inner.Protect(plaintext);

		public byte[] Unprotect(byte[] protectedData)
		{
			if (_failed)
			{
				return inner.Unprotect(protectedData);
			}

			_failed = true;
			throw new System.Security.Cryptography.CryptographicException("The provided payload could not be decrypted.", Cause());
		}

		private Exception? Cause() => fault switch
		{
			KeyRingFault.Db => new TestDbException("db down"),
			KeyRingFault.Timeout => new TimeoutException("slow"),
			KeyRingFault.Io => new IOException("disk"),
			KeyRingFault.Socket => new System.Net.Sockets.SocketException(),
			KeyRingFault.AggregateDb => new InvalidOperationException("outer", new AggregateException(new ArgumentException("x"), new InvalidOperationException("mid", new TestDbException("db down")))),
			KeyRingFault.Unrelated => throw new NotImplementedException(),
			_ => new InvalidOperationException("unrelated"),
		};
	}
}
