using System;
using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>One raw activity as the projector reads it.</summary>
/// <param name="ActivityId">The Garmin activity id.</param>
/// <param name="StartTimeLocal">The local start time, no zone.</param>
/// <param name="Meta">The activity summary as JSON text.</param>
/// <param name="FitSha256">The sha256 of the zip the FIT values come from, or <see langword="null"/> without a stored file.</param>
/// <param name="FitVersion">The version of the extraction rules that produced <paramref name="Fit"/>, or <see langword="null"/> without a stored file.</param>
/// <param name="Fit">The FIT values, or <see langword="null"/> when there is no FIT file.</param>
/// <param name="Rules">The ordered run-classification rules in force.</param>
/// <param name="WorkoutTypeOverride">The user's manual workout type for the activity, or <see langword="null"/> without one; it wins over the rules and the treadmill check on a run.</param>
public sealed record ActivityInput(long ActivityId, DateTime StartTimeLocal, string Meta, string? FitSha256, int? FitVersion, FitValues? Fit, IReadOnlyList<RunClassificationRule> Rules, WorkoutType? WorkoutTypeOverride = null);
