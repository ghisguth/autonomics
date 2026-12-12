using System;

using Autonomics.Models;

namespace Autonomics.Analytics.Rollups;

/// <summary>Decides the <see cref="ActivityKind"/> of an activity; one owner for every report that counts runs, strength sessions and swims.</summary>
public static class ActivityKinds
{
	/// <summary>Classifies an activity. No activity name is read.</summary>
	/// <param name="typeKey">The Garmin type key, or <see langword="null"/>.</param>
	/// <param name="workoutType">The stored workout type (set exactly for runs, <c>other</c> included), or <see langword="null"/>.</param>
	/// <returns>A run when <paramref name="workoutType"/> is set, else strength when the key contains <c>strength</c>, a swim when it contains <c>swimming</c>, else other.</returns>
	public static ActivityKind Of(string? typeKey, string? workoutType)
	{
		if (workoutType is not null)
		{
			return ActivityKind.Run;
		}

		if (typeKey is null)
		{
			return ActivityKind.Other;
		}

		if (typeKey.Contains("strength", StringComparison.Ordinal))
		{
			return ActivityKind.Strength;
		}

		return typeKey.Contains("swimming", StringComparison.Ordinal) ? ActivityKind.Swim : ActivityKind.Other;
	}
}
