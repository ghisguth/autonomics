namespace Autonomics.Garmin.Auth;

/// <summary>What a sync gets when it asks for a way into Garmin Connect: a token (<see cref="GarminAccessGranted"/>), a reason it must not go (<see cref="GarminAccessDenied"/>), or a reason to try again later (<see cref="GarminAccessUnavailable"/>). The union is closed (the constructor is private protected).</summary>
public abstract record GarminAccess
{
	private protected GarminAccess()
	{
	}
}
