using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics;
using Autonomics.Models;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IWellnessStore"/>: read-only, untracked.</summary>
public sealed class WellnessStore : IWellnessStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;

	/// <summary>Initializes a new instance of the <see cref="WellnessStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	public WellnessStore(IDbContextFactory<AutonomicsDbContext> contextFactory)
	{
		_contextFactory = contextFactory;
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<DailyWellnessDto>> GetDaysAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.DailyWellness.AsNoTracking()
			.Where(e => e.Date >= firstDay && e.Date <= lastDay)
			.OrderBy(e => e.Date)
			.Select(e => new DailyWellnessDto
			{
				Date = e.Date,
				BpSystolic = e.BpSystolic,
				BpDiastolic = e.BpDiastolic,
				RestingHrBpm = e.RestingHrBpm,
				MaxHrBpm = e.MaxHrBpm,
				Spo2AvgPercent = e.Spo2AvgPercent,
				Spo2LowestPercent = e.Spo2LowestPercent,
				Spo2SleepAvgPercent = e.Spo2SleepAvgPercent,
				RespirationWakingAvg = e.RespirationWakingAvg,
				RespirationSleepAvg = e.RespirationSleepAvg,
				ReadinessScore = e.ReadinessScore,
				RecoveryTimeH = e.RecoveryTimeH,
				HrvLastNightMs = e.HrvLastNightMs,
				Hrv7dAvgMs = e.Hrv7dAvgMs,
				HrvStatus = e.HrvStatus,
				HrvBaselineLowUpperMs = e.HrvBaselineLowUpperMs,
				HrvBaselineBalancedLowMs = e.HrvBaselineBalancedLowMs,
				HrvBaselineBalancedUpperMs = e.HrvBaselineBalancedUpperMs,
				SleepScore = e.SleepScore,
				SleepS = e.SleepS,
				SleepDeepPercent = e.SleepDeepPercent,
				SleepRemPercent = e.SleepRemPercent,
				SleepStressAvg = e.SleepStressAvg,
				StressAvg = e.StressAvg,
				BodyBatteryCharged = e.BodyBatteryCharged,
				BodyBatteryDrained = e.BodyBatteryDrained,
				Vo2Max = e.Vo2Max,
				FitnessAge = e.FitnessAge,
				HeatAcclimationPercent = e.HeatAcclimationPercent,
				AltitudeAcclimationPercent = e.AltitudeAcclimationPercent,
				LoadAerobicLow = e.LoadAerobicLow,
				LoadAerobicHigh = e.LoadAerobicHigh,
				LoadAnaerobic = e.LoadAnaerobic,
				LoadAerobicLowTargetMin = e.LoadAerobicLowTargetMin,
				LoadAerobicLowTargetMax = e.LoadAerobicLowTargetMax,
				LoadAerobicHighTargetMin = e.LoadAerobicHighTargetMin,
				LoadAerobicHighTargetMax = e.LoadAerobicHighTargetMax,
				LoadAnaerobicTargetMin = e.LoadAnaerobicTargetMin,
				LoadAnaerobicTargetMax = e.LoadAnaerobicTargetMax,
				LoadBalanceFeedback = e.LoadBalanceFeedback,
				Acwr = e.Acwr,
				AcuteLoad = e.AcuteLoad,
				ChronicLoad = e.ChronicLoad,
				AcuteLoadOptimalMin = e.AcuteLoadOptimalMin,
				AcuteLoadOptimalMax = e.AcuteLoadOptimalMax,
				AcwrStatus = e.AcwrStatus,
				TrainingStatus = e.TrainingStatus,
				FitnessTrend = e.FitnessTrend,
				Steps = e.Steps,
				StepGoal = e.StepGoal,
				VigorousMinutes = e.VigorousMinutes,
				ActiveKcal = e.ActiveKcal,
				BmrKcal = e.BmrKcal,
				HydrationMl = e.HydrationMl,
				SweatLossMl = e.SweatLossMl,
			})
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<Vo2Reading>> GetVo2HistoryAsync(CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.DailyWellness.AsNoTracking()
			.OrderBy(e => e.Date)
			.Select(e => new Vo2Reading
			{
				Date = e.Date,
				Vo2Max = e.Vo2Max,
				LoadAerobicHigh = e.LoadAerobicHigh,
				LoadAerobicLow = e.LoadAerobicLow,
				StressAvg = e.StressAvg,
				HrvLastNightMs = e.HrvLastNightMs,
			})
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<BodyMeasurementDto>> GetBodyAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await context.BodyMeasurements.AsNoTracking()
			.Where(e => e.Date >= firstDay && e.Date <= lastDay)
			.OrderBy(e => e.MeasuredLocal)
			.ThenBy(e => e.Kind)
			.ThenBy(e => e.Seq)
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var scaleKind = WireValues.ToText(FitIndexKind.Scale);
		var history = await context.BodyMeasurements.AsNoTracking()
			.Where(e => e.Kind == scaleKind && e.WeightKg != null && e.Date <= lastDay)
			.Select(e => new WeightReading { MeasuredLocal = e.MeasuredLocal, WeightKg = e.WeightKg!.Value })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var trend = WeightTrend.Calculate(history);
		return [.. rows.Select(e => new BodyMeasurementDto
		{
			Kind = WireValues.ParseFitIndexKind(e.Kind),
			MeasuredLocal = e.MeasuredLocal,
			Seq = e.Seq,
			Date = e.Date,
			WeightKg = e.WeightKg,
			Bmi = e.Bmi,
			BodyFatPercent = e.BodyFatPercent,
			FatFreeKg = e.FatFreeKg,
			SubcutaneousFatPercent = e.SubcutaneousFatPercent,
			VisceralFat = e.VisceralFat,
			BodyWaterPercent = e.BodyWaterPercent,
			SkeletalMusclePercent = e.SkeletalMusclePercent,
			MuscleMassKg = e.MuscleMassKg,
			BoneMassKg = e.BoneMassKg,
			ProteinPercent = e.ProteinPercent,
			BmrKcal = e.BmrKcal,
			MetabolicAge = e.MetabolicAge,
			NeckCm = e.NeckCm,
			ShoulderCm = e.ShoulderCm,
			ChestCm = e.ChestCm,
			WaistCm = e.WaistCm,
			AbdomenCm = e.AbdomenCm,
			HipCm = e.HipCm,
			BicepsLeftCm = e.BicepsLeftCm,
			BicepsRightCm = e.BicepsRightCm,
			ThighLeftCm = e.ThighLeftCm,
			ThighRightCm = e.ThighRightCm,
			CalfLeftCm = e.CalfLeftCm,
			CalfRightCm = e.CalfRightCm,
			WaistHipRatio = e.WaistHipRatio,
			WeightTrendKg = e.Kind == scaleKind && e.WeightKg is not null ? trend[e.MeasuredLocal] : null,
		})];
	}

	/// <inheritdoc />
	public async Task<BodyLastDto> GetBodyLastAsync(FitIndexKind kind, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var kindText = WireValues.ToText(kind);
		var latest = await context.BodyMeasurements.AsNoTracking()
			.Where(e => e.Kind == kindText)
			.OrderByDescending(e => e.MeasuredLocal)
			.Select(e => new { e.Date })
			.FirstOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
		return new BodyLastDto { Kind = kind, Date = latest?.Date };
	}
}
