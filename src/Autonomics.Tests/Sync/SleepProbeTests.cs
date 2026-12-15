using Autonomics.Sync;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Sync;

public sealed class SleepProbeTests
{
	private const string ValidPayload = """{"dailySleepDTO":{"sleepEndTimestampLocal":1796544162000,"sleepEndTimestampGMT":1796572962000}}""";
	private static readonly DateOnly WatchDay = new(2026, 12, 6);
	private static readonly DateTimeOffset WakePassed = new(2026, 12, 6, 17, 0, 0, TimeSpan.Zero);
	private static readonly DateTimeOffset WakePending = new(2026, 12, 6, 15, 0, 0, TimeSpan.Zero);

	[Fact]
	public void WokeOnShouldBeTrueWhenTheWatchDayIsTheProbeDayAndTheWakeInstantHasPassed()
	{
		SleepProbe.WokeOn(WatchDay, ValidPayload, WakePassed).ShouldBeTrue();
	}

	[Fact]
	public void WokeOnShouldBeFalseWhenTheWakeInstantIsAfterNow()
	{
		SleepProbe.WokeOn(WatchDay, ValidPayload, WakePending).ShouldBeFalse();
	}

	[Fact]
	public void WokeOnShouldBeFalseWhenTheProbeDayIsNotTheWatchDay()
	{
		SleepProbe.WokeOn(WatchDay.AddDays(1), ValidPayload, WakePassed).ShouldBeFalse();
	}

	[Fact]
	public void WokeOnShouldBeFalseWithoutDailySleepDto()
	{
		SleepProbe.WokeOn(WatchDay, """{"sleepEndTimestampLocal":1796544162000,"sleepEndTimestampGMT":1796572962000}""", WakePassed).ShouldBeFalse();
	}

	[Theory]
	[InlineData("""{"dailySleepDTO":{"sleepEndTimestampGMT":1796572962000}}""")]
	[InlineData("""{"dailySleepDTO":{"sleepEndTimestampLocal":1796544162000}}""")]
	[InlineData("""{"dailySleepDTO":{}}""")]
	public void WokeOnShouldBeFalseWithoutEitherTimestamp(string payload)
	{
		SleepProbe.WokeOn(WatchDay, payload, WakePassed).ShouldBeFalse();
	}

	[Fact]
	public void WokeOnShouldBeFalseWhenATimestampIsAString()
	{
		SleepProbe.WokeOn(WatchDay, """{"dailySleepDTO":{"sleepEndTimestampLocal":"1796544162000","sleepEndTimestampGMT":1796572962000}}""", WakePassed).ShouldBeFalse();
	}

	[Fact]
	public void WokeOnShouldBeFalseForUnparseableJson()
	{
		SleepProbe.WokeOn(WatchDay, "<not json", WakePassed).ShouldBeFalse();
	}
}
