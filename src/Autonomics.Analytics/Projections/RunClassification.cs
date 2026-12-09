using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>The outcome of the run-classification rules for one activity.</summary>
/// <param name="Type">The type, or <see langword="null"/> for an activity that is not a run.</param>
/// <param name="Rule">The name of the rule that matched, or <see langword="null"/> when none did.</param>
public sealed record RunClassification(WorkoutType? Type, string? Rule);
