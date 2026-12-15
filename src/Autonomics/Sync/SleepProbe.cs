using System;
using System.Text.Json;

namespace Autonomics.Sync;

/// <summary>The rule for whether the watch woke on the probe day (docs/architecture/GARMIN.md §4): one pure static method, unit-testable without a session.</summary>
internal static class SleepProbe
{
	/// <summary>
	/// Returns true only when the payload's committed sleep ended on <paramref name="probeDay"/> — Garmin encodes the watch wall clock as epoch
	/// milliseconds as if UTC, so <c>sleepEndTimestampLocal</c> is read back as a UTC date — and the wake instant <c>sleepEndTimestampGMT</c> is not after
	/// <paramref name="now"/>. Anything absent or malformed is false; unparseable JSON is false without throwing.
	/// </summary>
	/// <param name="probeDay">The day to probe.</param>
	/// <param name="payload">The raw daily sleep JSON.</param>
	/// <param name="now">The current instant.</param>
	/// <returns>True only when the watch woke on <paramref name="probeDay"/> and that instant has passed.</returns>
	public static bool WokeOn(DateOnly probeDay, string payload, DateTimeOffset now)
	{
		try
		{
			using var document = JsonDocument.Parse(payload);
			var root = document.RootElement;
			if (root.ValueKind != JsonValueKind.Object
				|| !root.TryGetProperty("dailySleepDTO", out var dto)
				|| dto.ValueKind != JsonValueKind.Object
				|| !TryEpochMs(dto, "sleepEndTimestampLocal", out var localMs)
				|| !TryEpochMs(dto, "sleepEndTimestampGMT", out var gmtMs))
			{
				return false;
			}

			var watchDay = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(localMs).UtcDateTime);
			return watchDay == probeDay && DateTimeOffset.FromUnixTimeMilliseconds(gmtMs) <= now;
		}
		catch (JsonException)
		{
			// An unparseable payload has no wake day; the probe simply does not fire.
			return false;
		}
		catch (ArgumentOutOfRangeException)
		{
			// An epoch-millisecond value outside DateTimeOffset's range is malformed, not a wake.
			return false;
		}
	}

	private static bool TryEpochMs(JsonElement dto, string name, out long milliseconds)
	{
		milliseconds = 0;
		return dto.TryGetProperty(name, out var value)
			&& value.ValueKind == JsonValueKind.Number
			&& value.TryGetInt64(out milliseconds);
	}
}
