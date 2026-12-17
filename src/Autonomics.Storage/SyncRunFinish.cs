using System;

using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>What a finished sync run records on its <c>sync_runs</c> row.</summary>
/// <param name="Status">The outcome.</param>
/// <param name="AuthStatus">The Garmin authentication status to record, or <see langword="null"/> to keep the one the run started with.</param>
/// <param name="DailyUpserts">The daily payloads inserted or replaced.</param>
/// <param name="ActivitiesAdded">The new activities stored.</param>
/// <param name="Failures">The failed calls and stores.</param>
/// <param name="CountsJson">The per-endpoint counts (numbers only, never a body).</param>
/// <param name="Error">The error text, never a message that can quote a payload, or <see langword="null"/>.</param>
/// <param name="ResumeFrom">The oldest day of the window that must be fetched again: one with no successful daily call, or one the next day's 7-day
/// minimum leaves out (<c>window_to - 6</c> or older) where an endpoint the projections read failed with <c>ServerError</c> or <c>Transport</c>, unless
/// the last success already resumed for it (one retry, then the day is given up); a <c>backfill</c> run holds every day whose projected-endpoint call
/// failed with <c>ServerError</c> or <c>Transport</c>, with no 7-day bound and no retry guard: the backfill job re-fetches [the resume day, its
/// <c>window_to</c>] once more before walking on — a retry row records no <c>resume_from</c>, its absence the once-only marker — and a day that
/// fails again is given up; only a partial run can have one, else <see langword="null"/>.</param>
/// <param name="FailedStepsJson">The failed steps as a JSON array (names, days, kinds and HTTP status codes only, never a body).</param>
public sealed record SyncRunFinish(SyncRunStatus Status, string? AuthStatus, int DailyUpserts, int ActivitiesAdded, int Failures, string CountsJson, string? Error, DateOnly? ResumeFrom = null, string FailedStepsJson = "[]");
