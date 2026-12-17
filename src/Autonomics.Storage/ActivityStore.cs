using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Activities;
using Autonomics.Analytics.Strength;
using Autonomics.Models;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="IActivityStore"/>: read-only, untracked, and the activity name is never selected. One projection feeds the list and the detail; the strength entries of every activity in the range are read; the calculator uses them for strength sessions only.</summary>
public sealed class ActivityStore : IActivityStore
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly IDbContextFactory<BlobDbContext>? _blobContextFactory;

	/// <summary>Initializes a new instance of the <see cref="ActivityStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="blobContextFactory">Creates contexts over the blob database, or <see langword="null"/> when none is configured.</param>
	public ActivityStore(IDbContextFactory<AutonomicsDbContext> contextFactory, IDbContextFactory<BlobDbContext>? blobContextFactory = null)
	{
		_contextFactory = contextFactory;
		_blobContextFactory = blobContextFactory;
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<ActivityFacts>> GetActivitiesAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var activities = context.Activities.AsNoTracking().Where(e => e.Date >= firstDay && e.Date <= lastDay);
		var rows = await Project(activities.OrderBy(e => e.StartTimeLocal).ThenBy(e => e.ActivityId))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var byActivity = await ReadSetsAsync(context, activities, cancellationToken);
		return [.. rows.Select(r => ToActivityFacts(r, byActivity[r.ActivityId]))];
	}

	/// <inheritdoc />
	public async Task<StoredActivity?> GetActivityAsync(long activityId, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var activities = context.Activities.AsNoTracking().Where(e => e.ActivityId == activityId);
		var row = await Project(activities)
			.SingleOrDefaultAsync(cancellationToken)
			.ConfigureAwait(false);
		if (row is null)
		{
			return null;
		}

		var byActivity = await ReadSetsAsync(context, activities, cancellationToken);
		var facts = ToActivityFacts(row, byActivity[row.ActivityId]);

		HrZoneProfileDto? profile = null;
		if (row.ZoneProfileId is { } profileId)
		{
			var entity = await context.HrZoneProfiles.AsNoTracking().FirstOrDefaultAsync(e => e.Id == profileId, cancellationToken).ConfigureAwait(false);
			profile = entity is null ? null : SettingsStore.ToProfileDto(entity);
		}

		var overridden = await context.ActivityWorkoutOverrides.AsNoTracking().AnyAsync(e => e.ActivityId == activityId, cancellationToken).ConfigureAwait(false);
		return new StoredActivity(facts, row.WorkoutRule, overridden, profile, row.FitSha256);
	}

	/// <inheritdoc />
	public async Task<byte[]?> GetFitZipAsync(long activityId, string sha256, CancellationToken cancellationToken)
	{
		if (_blobContextFactory is null)
		{
			return null;
		}

		await using var blobs = await _blobContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var blob = await blobs.ActivityFitBlobs.AsNoTracking().FirstOrDefaultAsync(e => e.ActivityId == activityId, cancellationToken).ConfigureAwait(false);
		return blob is not null && string.Equals(blob.Sha256, sha256, StringComparison.Ordinal) ? blob.ZipBytes : null;
	}

	// The one projection the list and the detail read; the list orders the rows by StartTimeLocal then ActivityId before projecting, the detail takes the single row.
	private static IQueryable<ActivityRow> Project(IQueryable<ActivityEntity> activities) =>
		activities.Select(e => new ActivityRow(
			e.ActivityId,
			e.StartTimeLocal,
			e.Date,
			e.TypeKey,
			e.WorkoutType,
			e.DistanceM,
			e.DurationS,
			e.MovingS,
			e.ElevationGainM,
			e.AvgSpeedMps,
			e.TrainingLoad,
			e.AerobicTe,
			e.AnaerobicTe,
			e.AvgRespiration,
			e.AvgHrBpm,
			e.MaxHrBpm,
			e.AvgPowerW,
			e.WPerBpm,
			e.DecouplingPercent,
			e.Fastest1kS,
			e.Fastest5kS,
			e.HrSource,
			e.Z1S,
			e.Z2S,
			e.Z3S,
			e.Z4S,
			e.Z5S,
			e.WorkoutRule,
			e.ZoneProfileId,
			e.FitSha256));

	// The strength entries of the given activities in entry order (ActivityId, then Ordinal), keyed by activity.
	private static async Task<ILookup<long, StrengthSetFacts>> ReadSetsAsync(AutonomicsDbContext context, IQueryable<ActivityEntity> activities, CancellationToken cancellationToken)
	{
		var entries = await context.StrengthSets.AsNoTracking()
			.Join(activities, s => s.ActivityId, a => a.ActivityId, (s, _) => s)
			.OrderBy(s => s.ActivityId)
			.ThenBy(s => s.Ordinal)
			.Select(s => new { s.ActivityId, Facts = new StrengthSetFacts { Category = s.Category, Exercise = s.Exercise, Sets = s.Sets, Reps = s.Reps, MaxWeightKg = s.MaxWeightKg, VolumeKg = s.VolumeKg } })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		return entries.ToLookup(e => e.ActivityId, e => e.Facts);
	}

	private static ActivityFacts ToActivityFacts(ActivityRow row, IEnumerable<StrengthSetFacts> sets) => new()
	{
		ActivityId = row.ActivityId,
		StartTimeLocal = row.StartTimeLocal,
		Date = row.Date,
		TypeKey = row.TypeKey,
		WorkoutType = row.WorkoutType,
		DistanceM = row.DistanceM,
		DurationS = row.DurationS,
		MovingS = row.MovingS,
		ElevationGainM = row.ElevationGainM,
		AvgSpeedMps = row.AvgSpeedMps,
		TrainingLoad = row.TrainingLoad,
		AerobicTe = row.AerobicTe,
		AnaerobicTe = row.AnaerobicTe,
		AvgRespiration = row.AvgRespiration,
		AvgHrBpm = row.AvgHrBpm,
		MaxHrBpm = row.MaxHrBpm,
		AvgPowerW = row.AvgPowerW,
		WPerBpm = row.WPerBpm,
		DecouplingPercent = row.DecouplingPercent,
		Fastest1kS = row.Fastest1kS,
		Fastest5kS = row.Fastest5kS,
		HrSource = row.HrSource,
		Z1S = row.Z1S,
		Z2S = row.Z2S,
		Z3S = row.Z3S,
		Z4S = row.Z4S,
		Z5S = row.Z5S,
		Sets = [.. sets],
	};

	private sealed record ActivityRow(
		long ActivityId,
		DateTime StartTimeLocal,
		DateOnly Date,
		string? TypeKey,
		string? WorkoutType,
		decimal? DistanceM,
		decimal? DurationS,
		decimal? MovingS,
		decimal? ElevationGainM,
		decimal? AvgSpeedMps,
		decimal? TrainingLoad,
		decimal? AerobicTe,
		decimal? AnaerobicTe,
		decimal? AvgRespiration,
		int? AvgHrBpm,
		int? MaxHrBpm,
		int? AvgPowerW,
		decimal? WPerBpm,
		decimal? DecouplingPercent,
		decimal? Fastest1kS,
		decimal? Fastest5kS,
		string HrSource,
		int? Z1S,
		int? Z2S,
		int? Z3S,
		int? Z4S,
		int? Z5S,
		string? WorkoutRule,
		long? ZoneProfileId,
		string? FitSha256);
}
