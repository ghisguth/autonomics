namespace Autonomics.Garmin.Auth;

/// <summary>The outcome of a refresh. The refresh token rotates: the set in <see cref="GarminRefreshRefreshed"/> is the only valid one, and losing it forces a new login. The union is closed (the constructor is private protected).</summary>
public abstract record GarminRefreshResult
{
	private protected GarminRefreshResult()
	{
	}
}
