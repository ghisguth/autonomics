namespace Autonomics.Testing;

/// <summary>A <see cref="TimeProvider"/> that signals the due time of every timer created through it, by creation order, so a test waits for a timer's registration instead of polling in real time.</summary>
/// <param name="inner">The clock the timers run on; the test advances it.</param>
public sealed class SignallingTimeProvider(TimeProvider inner) : TimeProvider
{
	private readonly Lock _signals = new();
	private readonly List<TaskCompletionSource<TimeSpan>> _timers = [];
	private int _created;

	/// <summary>Gets the due time of the first timer created through this provider; the task completes when that timer is created, and it is already complete when the timer preceded the query.</summary>
	public Task<TimeSpan> FirstTimerDue => TimerCreatedAsync(0);

	public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

	public override long TimestampFrequency => inner.TimestampFrequency;

	/// <summary>Gets the due time of the <paramref name="index"/>-th timer created through this provider, counting from the first; the task completes when that timer is created, and it is already complete when the timer preceded the query.</summary>
	public Task<TimeSpan> TimerCreatedAsync(int index)
	{
		Task<TimeSpan> created;
		lock (_signals)
		{
			created = SignalAt(index).Task;
		}

		return created;
	}

	public override DateTimeOffset GetUtcNow() => inner.GetUtcNow();

	public override long GetTimestamp() => inner.GetTimestamp();

	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
	{
		var timer = inner.CreateTimer(callback, state, dueTime, period);
		lock (_signals)
		{
			SignalAt(_created).TrySetResult(dueTime);
			_created++;
		}

		return timer;
	}

	// The signal of the timer at index, created on demand: a query pads past the timers created so far, and a timer created with none asked for still finds its slot.
	private TaskCompletionSource<TimeSpan> SignalAt(int index)
	{
		while (_timers.Count <= index)
		{
			_timers.Add(new(TaskCreationOptions.RunContinuationsAsynchronously));
		}

		return _timers[index];
	}
}
