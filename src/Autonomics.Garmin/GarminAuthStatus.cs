namespace Autonomics.Garmin;

/// <summary>The Garmin authentication state machine (docs/architecture/GARMIN.md §2).</summary>
public enum GarminAuthStatus
{
	/// <summary>No Garmin account is configured in this environment (bootstrap, local development without a mock).</summary>
	NotConfigured,

	/// <summary>Tokens are valid; a sync may contact Garmin.</summary>
	Connected,

	/// <summary>Tokens expired or were rejected; the user must re-authenticate.</summary>
	Expired,

	/// <summary>A login is waiting for the user's MFA code.</summary>
	MfaPending,

	/// <summary>The last login attempt failed (wrong password, MFA rejected).</summary>
	Failed,
}
