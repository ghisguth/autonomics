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
/// <param name="ResumeFrom">The oldest day of the window that had no successful daily call (a <c>succeeded</c> or <c>partial</c> run only), or <see langword="null"/>.</param>
/// <param name="FailedStepsJson">The failed steps as a JSON array (names, days, kinds and HTTP status codes only, never a body).</param>
public sealed record SyncRunFinish(SyncRunStatus Status, string? AuthStatus, int DailyUpserts, int ActivitiesAdded, int Failures, string CountsJson, string? Error, DateOnly? ResumeFrom = null, string FailedStepsJson = "[]");
