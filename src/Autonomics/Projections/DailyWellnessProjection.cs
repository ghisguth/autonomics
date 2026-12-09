using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Projections;
using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Projections;

/// <summary>Rebuilds <c>daily_wellness</c> from <c>garmin_daily_raw</c> with <see cref="DailyWellnessProjector"/>.</summary>
public sealed class DailyWellnessProjection : IProjection
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;

	/// <summary>Initializes a new instance of the <see cref="DailyWellnessProjection"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="timeProvider">The clock that stamps <c>projected_at</c>.</param>
	public DailyWellnessProjection(IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider)
	{
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
	}

	/// <inheritdoc />
	public ReprocessScope Scope => ReprocessScope.Daily;

	/// <inheritdoc />
	public async Task<int> ReprocessAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		// Two concurrent runs would otherwise both insert the same dates; the second waits for the first to commit.
		await context.Database.ExecuteSqlRawAsync("LOCK TABLE daily_wellness IN SHARE ROW EXCLUSIVE MODE", cancellationToken).ConfigureAwait(false);

		var projectedAt = _timeProvider.GetUtcNow();
		var rows = await ProjectAsync(context, fromDate, toDate, projectedAt, cancellationToken).ConfigureAwait(false);

		// The raw stream is finished (Npgsql has no MARS), so the range can be replaced: a day whose raw rows are gone loses its row.
		var existing = context.DailyWellness.Where(e => (fromDate == null || e.Date >= fromDate) && (toDate == null || e.Date <= toDate));
		await existing.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
		context.DailyWellness.AddRange(rows);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		return rows.Count;
	}

	/// <summary>Copies a projected row into its entity.</summary>
	/// <param name="row">The row.</param>
	/// <param name="projectedAt">When the run projected it.</param>
	/// <returns>The entity.</returns>
	internal static DailyWellnessEntity ToEntity(DailyWellnessRow row, DateTimeOffset projectedAt) => new()
	{
		Date = row.Date,
		BpSystolic = row.BpSystolic,
		BpDiastolic = row.BpDiastolic,
		RestingHrBpm = row.RestingHrBpm,
		MaxHrBpm = row.MaxHrBpm,
		Spo2AvgPercent = row.Spo2AvgPercent,
		Spo2LowestPercent = row.Spo2LowestPercent,
		Spo2SleepAvgPercent = row.Spo2SleepAvgPercent,
		RespirationWakingAvg = row.RespirationWakingAvg,
		RespirationSleepAvg = row.RespirationSleepAvg,
		ReadinessScore = row.ReadinessScore,
		RecoveryTimeH = row.RecoveryTimeH,
		HrvLastNightMs = row.HrvLastNightMs,
		Hrv7dAvgMs = row.Hrv7dAvgMs,
		HrvStatus = row.HrvStatus,
		SleepScore = row.SleepScore,
		SleepS = row.SleepS,
		SleepDeepPercent = row.SleepDeepPercent,
		SleepRemPercent = row.SleepRemPercent,
		SleepStressAvg = row.SleepStressAvg,
		StressAvg = row.StressAvg,
		BodyBatteryCharged = row.BodyBatteryCharged,
		BodyBatteryDrained = row.BodyBatteryDrained,
		Vo2Max = row.Vo2Max,
		FitnessAge = row.FitnessAge,
		HeatAcclimationPercent = row.HeatAcclimationPercent,
		AltitudeAcclimationPercent = row.AltitudeAcclimationPercent,
		LoadAerobicLow = row.LoadAerobicLow,
		LoadAerobicHigh = row.LoadAerobicHigh,
		LoadAnaerobic = row.LoadAnaerobic,
		Acwr = row.Acwr,
		TrainingStatus = row.TrainingStatus,
		FitnessTrend = row.FitnessTrend,
		TrainingDeviceId = row.TrainingDeviceId,
		Steps = row.Steps,
		VigorousMinutes = row.VigorousMinutes,
		ActiveKcal = row.ActiveKcal,
		BmrKcal = row.BmrKcal,
		HydrationMl = row.HydrationMl,
		SweatLossMl = row.SweatLossMl,
		SourceEndpoints = [.. row.SourceEndpoints],
		ProjectorVersion = row.ProjectorVersion,
		ProjectedAt = projectedAt,
	};

	// Streams the raw rows in (date, endpoint) order and projects each date as it completes: the payloads (hundreds of MB over a
	// full archive) are never held at once, only one day's and the projected rows.
	private static async Task<List<DailyWellnessEntity>> ProjectAsync(AutonomicsDbContext context, DateOnly? fromDate, DateOnly? toDate, DateTimeOffset projectedAt, CancellationToken cancellationToken)
	{
		var endpoints = DailyWellnessProjector.Endpoints.ToArray();
		var raw = context.GarminDailyRaw.AsNoTracking()
			.Where(r => endpoints.Contains(r.Endpoint) && (fromDate == null || r.Date >= fromDate) && (toDate == null || r.Date <= toDate))
			.OrderBy(r => r.Date)
			.ThenBy(r => r.Endpoint);

		var rows = new List<DailyWellnessEntity>();
		var day = default(DateOnly);
		var payloads = new Dictionary<string, string>(StringComparer.Ordinal);
		await foreach (var entry in raw.AsAsyncEnumerable().WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			if (payloads.Count > 0 && entry.Date != day)
			{
				rows.Add(ToEntity(DailyWellnessProjector.Project(new DailyRawDay(day, payloads)), projectedAt));
				payloads.Clear();
			}

			day = entry.Date;
			payloads[entry.Endpoint] = entry.Payload;
		}

		if (payloads.Count > 0)
		{
			rows.Add(ToEntity(DailyWellnessProjector.Project(new DailyRawDay(day, payloads)), projectedAt));
		}

		return rows;
	}
}
