using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>
/// Gives a run its workout type from the ordered rules (ANALYTICS.md §4). Pure: the rules are an input, so the same run and the
/// same rules always give the same answer.
/// </summary>
public static class RunClassifier
{
	/// <summary>The rule name a manual workout-type override projects as (<c>activities.workout_rule</c>), never a user rule's name.</summary>
	public const string ManualOverrideRule = "Manual override";

	private const decimal MetersPerKilometer = 1000m;
	private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(100);

	/// <summary>Classifies an activity.</summary>
	/// <param name="facts">What the rules can see of the activity.</param>
	/// <param name="rules">The ordered rules; the first match wins.</param>
	/// <returns>No type for an activity that is not a run; otherwise the first matching rule, or <see cref="WorkoutType.Other"/> without a rule.</returns>
	public static RunClassification Classify(RunFacts facts, IReadOnlyList<RunClassificationRule> rules)
	{
		ArgumentNullException.ThrowIfNull(facts);
		ArgumentNullException.ThrowIfNull(rules);
		if (!facts.IsRun)
		{
			return new RunClassification(null, null);
		}

		// The treadmill is a place, not a workout: no user rule may pull it into an outdoor type.
		if (facts.IsTreadmill || facts.TypeKey == "treadmill_running")
		{
			return new RunClassification(WorkoutType.Treadmill, null);
		}

		foreach (var rule in rules)
		{
			if (Matches(rule, facts))
			{
				return new RunClassification(rule.WorkoutType, rule.Name);
			}
		}

		return new RunClassification(WorkoutType.Other, null);
	}

	/// <summary>Gets the name a workout type has on the wire and in <c>activities.workout_type</c>.</summary>
	/// <param name="type">The type.</param>
	/// <returns>The name, e.g. <c>longZ2</c>.</returns>
	public static string WireName(WorkoutType type) => JsonSerializer.SerializeToElement(type).GetString()!;

	// A null value fails a predicate that needs it; it is never read as 0.
	// Bounds are compared as doubles: the settings validator accepts any double, and a bound beyond decimal's range must not throw.
	// Internal: the route rules of a comparison match on the same inclusive bands (M4.67).
	internal static bool InRange(decimal? value, double? min, double? max)
	{
		if (min is null && max is null)
		{
			return true;
		}

		return value is { } number && (min is not { } low || (double)number >= low) && (max is not { } high || (double)number <= high);
	}

	// Internal: the route rules of a comparison match on the same pattern semantics (M4.67).
	internal static bool NameMatches(string? name, string? pattern)
	{
		if (pattern is null)
		{
			return true;
		}

		try
		{
			return name is not null && Regex.IsMatch(name, pattern, RegexOptions.None, RegexTimeout);
		}
		catch (RegexMatchTimeoutException)
		{
			return false;
		}
	}

	private static bool Matches(RunClassificationRule rule, RunFacts facts) =>
		(rule.TypeKeys.Count == 0 || (facts.TypeKey is not null && rule.TypeKeys.Contains(facts.TypeKey)))
		&& InRange(facts.DistanceM, rule.MinDistanceM, rule.MaxDistanceM)
		&& InRange(facts.DurationS, rule.MinDurationS, rule.MaxDurationS)
		&& InRange(ElevationPerKilometer(facts), rule.MinElevationGainMPerKm, rule.MaxElevationGainMPerKm)
		&& InZone(facts, rule)
		&& (rule.StructuredWorkout is not { } structured || structured == facts.StructuredWorkout)
		&& NameMatches(facts.Name, rule.NamePattern);

	private static decimal? ElevationPerKilometer(RunFacts facts) =>
		facts.ElevationGainM is { } gain && facts.DistanceM is > 0 and var distance ? gain / (distance / MetersPerKilometer) : null;

	private static bool InZone(RunFacts facts, RunClassificationRule rule) =>
		rule.Zone is not { } zone
		|| rule.MinZoneS is not { } minSeconds
		|| (facts.Zones is { } zones && zone >= 1 && zone <= zones.Count && zones[zone - 1] is { } seconds && seconds >= minSeconds);
}
