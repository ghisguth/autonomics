namespace Autonomics.Garmin.Auth;

/// <summary>The outcome of a login or an MFA verify. No <c>ToString</c> shows a token, a ticket or a challenge id, so a result can be logged. The cases are <see cref="GarminLoginConnected"/>, <see cref="GarminLoginMfaRequired"/> and <see cref="GarminLoginFailed"/>; the union is closed (the constructor is private protected).</summary>
public abstract record GarminLoginResult
{
	private protected GarminLoginResult()
	{
	}
}
