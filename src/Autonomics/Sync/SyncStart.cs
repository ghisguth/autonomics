namespace Autonomics.Sync;

/// <summary>What <see cref="ISyncService.StartAsync"/> did: <see cref="SyncStarted"/>, <see cref="SyncAlreadyRunning"/> or <see cref="SyncSkipped"/>. The union is closed (the constructor is internal).</summary>
public abstract record SyncStart
{
	internal SyncStart()
	{
	}
}
