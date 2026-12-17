namespace Autonomics.Testing;

/// <summary>A <see cref="TimeProvider"/> that signals the due time of the first timer created through it, so a test waits for the timer's registration instead of polling in real time.</summary>
/// <param name="inner">The clock the timers run on; the test advances it.</param>
public sealed class SignallingTimeProvider(TimeProvider inner) : TimeProvider
{
	private readonly TaskCompletionSource<TimeSpan> _firstTimer = new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <summary>Gets the due time of the first timer created through this provider; the task completes when that timer is created.</summary>
	public Task<TimeSpan> FirstTimerDue => _firstTimer.Task;

	public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

	public override long TimestampFrequency => inner.TimestampFrequency;

	public override DateTimeOffset GetUtcNow() => inner.GetUtcNow();

	public override long GetTimestamp() => inner.GetTimestamp();

	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
	{
		var timer = inner.CreateTimer(callback, state, dueTime, period);
		_firstTimer.TrySetResult(dueTime);
		return timer;
	}
}
