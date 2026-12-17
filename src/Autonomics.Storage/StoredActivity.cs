using Autonomics.Analytics.Activities;
using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>One stored activity as the detail route reads it: the facts, the matched rule, the override flag, the zone profile and the FIT hash.</summary>
/// <param name="Facts">The stored activity facts; the activity name is never part of it.</param>
/// <param name="WorkoutRule">The name of the rule that gave the workout type, or <see langword="null"/> when none matched.</param>
/// <param name="WorkoutTypeOverridden">Whether the workout type comes from a manual override rather than the automatic classification.</param>
/// <param name="ZoneProfile">The zone profile the zone seconds were computed against, or <see langword="null"/> without one.</param>
/// <param name="FitSha256">The sha256 of the stored FIT zip, or <see langword="null"/> without a stored file.</param>
public sealed record StoredActivity(ActivityFacts Facts, string? WorkoutRule, bool WorkoutTypeOverridden, HrZoneProfileDto? ZoneProfile, string? FitSha256);
