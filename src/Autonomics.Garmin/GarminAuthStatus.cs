namespace Autonomics.Garmin;

/// <summary>The Garmin authentication state machine (docs/architecture/GARMIN.md §2).</summary>
public enum GarminAuthStatus
{
	/// <summary>No Garmin e-mail is configured; computed, never stored.</summary>
	NotConfigured,

	/// <summary>Tokens are valid; a sync may contact Garmin.</summary>
	Connected,

	/// <summary>No usable session: never logged in, expired, rejected or unreadable; the user must log in.</summary>
	Expired,

	/// <summary>A login is waiting for the user's MFA code.</summary>
	MfaPending,

	/// <summary>The last login attempt failed (wrong password, MFA rejected).</summary>
	Failed,
}
