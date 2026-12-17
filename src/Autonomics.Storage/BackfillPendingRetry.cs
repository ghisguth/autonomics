using System;

namespace Autonomics.Storage;

/// <summary>A partial backfill chunk's durable retry: the range the next backfill fetches before it walks on (docs/architecture/GARMIN.md section 4, Backfill).</summary>
/// <param name="ResumeFrom">The partial chunk's <c>resume_from</c>: the oldest day the retry fetches again.</param>
/// <param name="WindowTo">The partial chunk's <c>window_to</c>: the retry range ends with it.</param>
public sealed record BackfillPendingRetry(DateOnly ResumeFrom, DateOnly WindowTo);
