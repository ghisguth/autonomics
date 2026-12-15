using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Rollups;
using Autonomics.Models;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IRollupStore"/>: read-only, untracked.</summary>
public sealed class RollupStore : IRollupStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;

	/// <summary>Initializes a new instance of the <see cref="RollupStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	public RollupStore(IDbContextFactory<AutonomicsDbContext> contextFactory)
	{
		_contextFactory = contextFactory;
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<WellnessDay>> GetWellnessAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.DailyWellness.AsNoTracking()
			.Where(e => e.Date >= firstDay && e.Date <= lastDay)
			.OrderBy(e => e.Date)
			.Select(e => new WellnessDay
			{
				Date = e.Date,
				RestingHrBpm = e.RestingHrBpm,
				HrvLastNightMs = e.HrvLastNightMs,
				StressAvg = e.StressAvg,
				SleepScore = e.SleepScore,
				ReadinessScore = e.ReadinessScore,
				BodyBatteryCharged = e.BodyBatteryCharged,
				BodyBatteryDrained = e.BodyBatteryDrained,
				LoadAerobicLow = e.LoadAerobicLow,
				LoadAerobicHigh = e.LoadAerobicHigh,
				LoadAnaerobic = e.LoadAnaerobic,
				Steps = e.Steps,
				ActiveKcal = e.ActiveKcal,
				VigorousMinutes = e.VigorousMinutes,
				SleepS = e.SleepS,
				Vo2Max = e.Vo2Max,
				Acwr = e.Acwr,
			})
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<ActivityFacts>> GetActivitiesAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.Activities.AsNoTracking()
			.Where(e => e.Date >= firstDay && e.Date <= lastDay)
			.OrderBy(e => e.StartTimeLocal)
			.Select(e => new ActivityFacts
			{
				Date = e.Date,
				TypeKey = e.TypeKey,
				WorkoutType = e.WorkoutType,
				DistanceM = e.DistanceM,
				DurationS = e.DurationS,
				MovingS = e.MovingS,
				TrainingLoad = e.TrainingLoad,
			})
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<BodyReading>> GetBodyAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await context.BodyMeasurements.AsNoTracking()
			.Where(e => e.Date >= firstDay && e.Date <= lastDay)
			.OrderBy(e => e.MeasuredLocal)
			.ThenBy(e => e.Seq)
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		return [.. rows.Select(e => new BodyReading(e.Date, e.MeasuredLocal, e.Seq, ToValues(e)))];
	}

	private static WeeklyBodyDto ToValues(BodyMeasurementEntity e) => new()
	{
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
	};
}
