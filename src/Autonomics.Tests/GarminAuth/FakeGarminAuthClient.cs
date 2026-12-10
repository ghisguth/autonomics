using Autonomics.Garmin.Auth;

using Microsoft.Extensions.Time.Testing;

namespace Autonomics.Tests.GarminAuth;

/// <summary>A Garmin stand-in that rotates like the real one: a used refresh token is rejected, and the one a refresh returns is the only valid one.</summary>
internal sealed class FakeGarminAuthClient : IGarminAuthClient
{
	private static readonly StepResult Step = new("di-refresh", StepOutcome.Success, 200, BodyKind.Json, null, null, null, 1, null);

	private readonly FakeTimeProvider _time;
	private int _rotations;

	public FakeGarminAuthClient(FakeTimeProvider time, string validRefreshToken)
	{
		_time = time;
		ValidRefreshToken = validRefreshToken;
	}

	/// <summary>Gets or sets the one refresh token Garmin still accepts.</summary>
	public string ValidRefreshToken { get; set; }

	public GarminLoginResult? LoginResult { get; set; }

	public GarminLoginResult? VerifyResult { get; set; }

	/// <summary>Gets or sets a canned refresh answer; null means "rotate like Garmin".</summary>
	public GarminRefreshResult? RefreshOverride { get; set; }

	/// <summary>Gets or sets a gate the refresh waits on after it has started.</summary>
	public TaskCompletionSource? RefreshHold { get; set; }

	public TaskCompletionSource RefreshStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	public int LoginCalls { get; private set; }

	public int VerifyCalls { get; private set; }

	public int RefreshRequests { get; private set; }

	public List<string> SeenPasswords { get; } = [];

	public List<string> SeenCodes { get; } = [];

	public List<string> SeenChallengeIds { get; } = [];

	public List<string?> RefreshTokensSent { get; } = [];

	public Task<GarminLoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken)
	{
		LoginCalls++;
		SeenPasswords.Add(password);
		return Task.FromResult(LoginResult ?? throw new InvalidOperationException("No login result set."));
	}

	public Task<GarminLoginResult> VerifyMfaAsync(string challengeId, string code, CancellationToken cancellationToken)
	{
		VerifyCalls++;
		SeenChallengeIds.Add(challengeId);
		SeenCodes.Add(code);
		return Task.FromResult(VerifyResult ?? throw new InvalidOperationException("No verify result set."));
	}

	public async Task<GarminRefreshResult> RefreshAsync(GarminTokenSet tokens, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(tokens);
		if (string.IsNullOrEmpty(tokens.RefreshToken))
		{
			return new GarminRefreshResult.Rejected(Step with { Outcome = StepOutcome.Rejected, Status = 0 });
		}

		RefreshRequests++;
		RefreshTokensSent.Add(tokens.RefreshToken);
		RefreshStarted.TrySetResult();
		if (RefreshHold is not null)
		{
#pragma warning disable VSTHRD003 // Reason: the test owns the hold and completes it itself; that is the point of the hold.
			await RefreshHold.Task.ConfigureAwait(false);
#pragma warning restore VSTHRD003
		}

		// A caller that passed its own token would see the cancellation here, after Garmin has already rotated.
		cancellationToken.ThrowIfCancellationRequested();
		if (RefreshOverride is not null)
		{
			return RefreshOverride;
		}

		if (tokens.RefreshToken != ValidRefreshToken)
		{
			return new GarminRefreshResult.Rejected(Step with { Outcome = StepOutcome.Rejected, Status = 400 });
		}

		_rotations++;
		ValidRefreshToken = $"refresh-{_rotations}";
		return new GarminRefreshResult.Refreshed(new GarminTokenSet($"access-{_rotations}", ValidRefreshToken, tokens.ClientId, _time.GetUtcNow().AddHours(1)));
	}
}
