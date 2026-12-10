using Autonomics.Garmin;
using Autonomics.Garmin.Auth;

namespace Autonomics.ComponentTests;

/// <summary>A Garmin session that answers a scripted state and outcome and records exactly what the auth routes handed it.</summary>
internal sealed class RecordingGarminSession : IGarminSession
{
	private readonly Lock _lock = new();
	private readonly List<string> _passwords = [];
	private readonly List<(string ChallengeId, string Code)> _verifies = [];

	public GarminSessionState State { get; set; } = new(GarminAuthStatus.Connected, null, null);

	public GarminLoginOutcome Outcome { get; set; } = new(GarminAuthStatus.Connected, null, null, null);

	public IReadOnlyList<string> Passwords
	{
		get
		{
			lock (_lock)
			{
				return [.. _passwords];
			}
		}
	}

	public IReadOnlyList<(string ChallengeId, string Code)> Verifies
	{
		get
		{
			lock (_lock)
			{
				return [.. _verifies];
			}
		}
	}

	public Task<GarminSessionState> GetStateAsync(CancellationToken cancellationToken) => Task.FromResult(State);

	public Task<GarminLoginOutcome> LoginAsync(string password, CancellationToken cancellationToken)
	{
		lock (_lock)
		{
			_passwords.Add(password);
		}

		return Task.FromResult(Outcome);
	}

	public Task<GarminLoginOutcome> VerifyMfaAsync(string challengeId, string code, CancellationToken cancellationToken)
	{
		lock (_lock)
		{
			_verifies.Add((challengeId, code));
		}

		return Task.FromResult(Outcome);
	}

	public Task<GarminAccess> GetAccessAsync(CancellationToken cancellationToken) => throw new NotSupportedException("The auth routes never ask for an access token.");

	public Task<GarminAccess> RefreshRejectedAsync(string rejectedAccessToken, CancellationToken cancellationToken) => throw new NotSupportedException("The auth routes never refresh.");
}
