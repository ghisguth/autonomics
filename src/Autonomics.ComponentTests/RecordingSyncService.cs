using Autonomics.Models;
using Autonomics.Sync;

namespace Autonomics.ComponentTests;

/// <summary>A sync service that answers a scripted result (or throws) and records which triggers started it.</summary>
internal sealed class RecordingSyncService : ISyncService
{
	private readonly Lock _lock = new();
	private readonly List<SyncTrigger> _triggers = [];
	private readonly List<bool> _cancellable = [];

	public Func<SyncStart> Result { get; set; } = () => new SyncStarted(Run(SyncRunStatus.Running), Task.FromResult(Run(SyncRunStatus.Succeeded)));

	public IReadOnlyList<SyncTrigger> Triggers
	{
		get
		{
			lock (_lock)
			{
				return [.. _triggers];
			}
		}
	}

	/// <summary>Gets, per start, whether the token the route passed could be cancelled.</summary>
	public IReadOnlyList<bool> Cancellable
	{
		get
		{
			lock (_lock)
			{
				return [.. _cancellable];
			}
		}
	}

	public static SyncRunDto Run(SyncRunStatus status, SyncTrigger trigger = SyncTrigger.Manual, string? error = null) => new()
	{
		Id = 41,
		Trigger = trigger,
		Status = status,
		StartedAt = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero),
		FinishedAt = status == SyncRunStatus.Running ? null : new DateTimeOffset(2026, 12, 10, 8, 0, 1, TimeSpan.Zero),
		Error = error,
	};

	public Task<SyncStart> StartAsync(SyncTrigger trigger, CancellationToken cancellationToken)
	{
		lock (_lock)
		{
			_triggers.Add(trigger);
			_cancellable.Add(cancellationToken.CanBeCanceled);
		}

		return Task.FromResult(Result());
	}
}
