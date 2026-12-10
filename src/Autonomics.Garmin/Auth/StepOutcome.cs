namespace Autonomics.Garmin.Auth;

/// <summary>What one request taught us.</summary>
public enum StepOutcome
{
	Success,
	MfaRequired,
	InvalidCredentials,
	RateLimited,
	Blocked,
	Rejected,
	Unexpected,
}

/// <summary>The shape of a response body, never the body itself.</summary>
public enum BodyKind
{
	Json,
	Html,
	Other,
}
