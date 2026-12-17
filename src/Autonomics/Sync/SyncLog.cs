using Autonomics.Models;

using Microsoft.Extensions.Logging;

namespace Autonomics.Sync;

/// <summary>The sync's log lines. They carry ids, step names, counts and error type names, never a body, a URI, a token, a display name or an exception message.</summary>
internal static partial class SyncLog
{
	[LoggerMessage(Level = LogLevel.Information, Message = "Sync run {RunId} ({Trigger}) {Status}: window {From} to {To}, counts {Counts}")]
	public static partial void RunFinished(ILogger logger, long runId, SyncTrigger trigger, SyncRunStatus status, string from, string to, string counts);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Sync step {Step} failed: {Failure} (HTTP {Status}, {Body} body, result {Result}, {ElapsedMs} ms, error {ErrorType})")]
	public static partial void StepFailed(ILogger logger, string step, string failure, int status, string body, string result, long elapsedMs, string errorType);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Sync probe {Step} failed: {Failure} (HTTP {Status})")]
	public static partial void ProbeFailed(ILogger logger, string step, string failure, int status);

	[LoggerMessage(Level = LogLevel.Warning, Message = "Sync projection {Scope} failed ({ErrorType}); the raw rows stay and POST /api/reprocess repairs the derived ones")]
	public static partial void ProjectionFailed(ILogger logger, string scope, string errorType);

	[LoggerMessage(Level = LogLevel.Error, Message = "Sync run {RunId} could not record its end ({ErrorType}); the next run marks it Abandoned")]
	public static partial void FinishFailed(ILogger logger, long runId, string errorType);
}
