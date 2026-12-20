using System;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading;

using Autonomics.Models;
using Autonomics.ServiceDefaults;

namespace Autonomics.Sync;

/// <summary>
/// The Garmin-sync instruments on the <see cref="AutonomicsMetrics"/> meter (docs/architecture/ARCHITECTURE.md, "Observability"):
/// runs by outcome and trigger, the run duration and the last success. The Prometheus names on the wire append
/// <c>_total</c> to the counter and the unit suffixes to the other two; the tag values are the wire names the
/// <see cref="SyncRunStatus"/> and <see cref="SyncTrigger"/> JSON members carry.
/// </summary>
internal static class SyncMetrics
{
	private static readonly Meter Meter = new(AutonomicsMetrics.MeterName);

	private static readonly Counter<long> Runs = Meter.CreateCounter<long>("autonomics.sync.runs", description: "Garmin-sync runs by outcome and trigger.");

	private static readonly Histogram<double> RunDuration = Meter.CreateHistogram<double>("autonomics.sync.run.duration", unit: "ms", description: "How long a Garmin-sync run took.");

	private static long LastSuccessUnixSeconds;

	// The observable gauge is created, not held: the meter owns it, and an observable gauge that observes nothing
	// exports no series — which is what the stale-sync alert's noDataState: OK waits for. A fresh process has no value
	// until it reads a last success or finishes a run, and a dead app's series goes stale and drops (M3.5), so no
	// deploy ever false-fires the alert.
	static SyncMetrics()
	{
		Meter.CreateObservableGauge(
			"autonomics.sync.last_success.timestamp",
			ObserveLastSuccess,
			unit: "s",
			description: "The start of the last successful Garmin-sync run, in Unix seconds.");
	}

	/// <summary>Records a run that reached its end: the counter, the duration from the run's own timestamps and — a succeeded run — the last-success stamp.</summary>
	internal static void RecordFinished(SyncRunDto finished)
	{
		Runs.Add(1, Tags(finished));
		if (finished.FinishedAt is { } finishedAt)
		{
			RunDuration.Record((finishedAt - finished.StartedAt).TotalMilliseconds, Tags(finished));
		}

		if (finished.Status == SyncRunStatus.Succeeded)
		{
			SetLastSuccess(finished.StartedAt);
		}
	}

	/// <summary>Records a run that never contacted Garmin (the cool-down, an authentication state): the counter only — it has no duration and moves no success.</summary>
	internal static void RecordSkipped(SyncRunDto skipped) => Runs.Add(1, Tags(skipped));

	/// <summary>Sets the last-success stamp; a restarted process recovers the true value at its first run, from the store it already reads.</summary>
	internal static void SetLastSuccess(DateTimeOffset when) => Interlocked.Exchange(ref LastSuccessUnixSeconds, when.ToUnixTimeSeconds());

	private static Measurement<long>[] ObserveLastSuccess()
	{
		var seconds = Interlocked.Read(ref LastSuccessUnixSeconds);
		return seconds > 0 ? [new Measurement<long>(seconds)] : [];
	}

	private static TagList Tags(SyncRunDto run) => new()
	{
		{ "sync_status", StatusName(run.Status) },
		{ "sync_trigger", TriggerName(run.Trigger) },
	};

	private static string StatusName(SyncRunStatus status) => status switch
	{
		SyncRunStatus.Running => "running",
		SyncRunStatus.Succeeded => "succeeded",
		SyncRunStatus.Partial => "partial",
		SyncRunStatus.Failed => "failed",
		SyncRunStatus.Skipped => "skipped",
		SyncRunStatus.Stub => "stub",
		_ => throw new ArgumentOutOfRangeException(nameof(status), status, "A SyncRunStatus without a wire name."),
	};

	private static string TriggerName(SyncTrigger trigger) => trigger switch
	{
		SyncTrigger.Schedule => "schedule",
		SyncTrigger.Manual => "manual",
		SyncTrigger.CatchUp => "catchUp",
		SyncTrigger.Backfill => "backfill",
		_ => throw new ArgumentOutOfRangeException(nameof(trigger), trigger, "A SyncTrigger without a wire name."),
	};
}
