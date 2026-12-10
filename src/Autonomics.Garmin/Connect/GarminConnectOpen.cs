namespace Autonomics.Garmin.Connect;

/// <summary>What opening a Connect session gives the sync: <see cref="GarminConnectOpened"/>, <see cref="GarminConnectDenied"/>, <see cref="GarminConnectUnavailable"/> or <see cref="GarminConnectFailed"/>. The union is closed (the constructor is internal).</summary>
public abstract record GarminConnectOpen
{
	internal GarminConnectOpen()
	{
	}
}
