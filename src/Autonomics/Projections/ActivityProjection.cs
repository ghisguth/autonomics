using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics;
using Autonomics.Analytics.Projections;
using Autonomics.Garmin.Fit;
using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Projections;

/// <summary>
/// Rebuilds <c>activities</c> and <c>strength_sets</c> from <c>garmin_activity_raw</c> and the stored FIT zips with
/// <see cref="ActivityProjector"/> and <see cref="FitScalarExtractor"/>.
/// </summary>
public sealed class ActivityProjection : IProjection
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly IDbContextFactory<BlobDbContext>? _blobContextFactory;
	private readonly ISettingsStore _settings;
	private readonly TimeProvider _timeProvider;

	/// <summary>Initializes a new instance of the <see cref="ActivityProjection"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the main database.</param>
	/// <param name="settings">Reads the HR zone profiles.</param>
	/// <param name="timeProvider">The clock that stamps <c>projected_at</c>.</param>
	/// <param name="blobContextFactory">Creates contexts over the blob database, or <see langword="null"/> when none is configured.</param>
	public ActivityProjection(IDbContextFactory<AutonomicsDbContext> contextFactory, ISettingsStore settings, TimeProvider timeProvider, IDbContextFactory<BlobDbContext>? blobContextFactory = null)
	{
		_contextFactory = contextFactory;
		_settings = settings;
		_timeProvider = timeProvider;
		_blobContextFactory = blobContextFactory;
	}

	/// <inheritdoc />
	public ReprocessScope Scope => ReprocessScope.Activities;

	/// <inheritdoc />
	public async Task<int> ReprocessAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken cancellationToken)
	{
		var profiles = await _settings.GetHrZoneProfilesAsync(cancellationToken).ConfigureAwait(false);
		var rules = (await _settings.GetAsync(cancellationToken).ConfigureAwait(false)).RunClassification.Rules;
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		// Two concurrent runs would otherwise both insert the same activities; the second waits for the first to commit.
		await context.Database.ExecuteSqlRawAsync("LOCK TABLE activities, strength_sets IN SHARE ROW EXCLUSIVE MODE", cancellationToken).ConfigureAwait(false);

		var projectedAt = _timeProvider.GetUtcNow();
		var rows = await ProjectAsync(context, profiles, rules, fromDate, toDate, cancellationToken).ConfigureAwait(false);

		// The raw stream is finished (Npgsql has no MARS), so the range can be replaced; an activity whose start moved across the edge is replaced too, by its id.
		var ids = rows.Select(r => r.ActivityId).ToArray();
		var existing = context.Activities.Where(e => ((fromDate == null || e.Date >= fromDate) && (toDate == null || e.Date <= toDate)) || ids.Contains(e.ActivityId));
		await existing.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
		context.Activities.AddRange(rows.Select(r => ToEntity(r, projectedAt)));
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		context.StrengthSets.AddRange(rows.SelectMany(r => r.Sets.Select(s => ToEntity(r.ActivityId, s, projectedAt))));
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		return rows.Count;
	}

	/// <summary>Copies a projected row into its entity.</summary>
	/// <param name="row">The row.</param>
	/// <param name="projectedAt">When the run projected it.</param>
	/// <returns>The entity.</returns>
	internal static ActivityEntity ToEntity(ActivityRow row, DateTimeOffset projectedAt) => new()
	{
		ActivityId = row.ActivityId,
		StartTimeLocal = row.StartTimeLocal,
		Date = row.Date,
		TypeKey = row.TypeKey,
		Name = row.Name,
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
		ZoneProfileId = row.ZoneProfileId,
		Z1S = row.Z1S,
		Z2S = row.Z2S,
		Z3S = row.Z3S,
		Z4S = row.Z4S,
		Z5S = row.Z5S,
		WorkoutType = row.WorkoutType,
		WorkoutRule = row.WorkoutRule,
		FitSha256 = row.FitSha256,
		FitVersion = row.FitVersion,
		ProjectorVersion = row.ProjectorVersion,
		ProjectedAt = projectedAt,
	};

	/// <summary>Copies a projected strength set into its entity.</summary>
	/// <param name="activityId">The activity the set belongs to.</param>
	/// <param name="row">The row.</param>
	/// <param name="projectedAt">When the run projected it.</param>
	/// <returns>The entity.</returns>
	internal static StrengthSetEntity ToEntity(long activityId, StrengthSetRow row, DateTimeOffset projectedAt) => new()
	{
		ActivityId = activityId,
		Ordinal = row.Ordinal,
		Category = row.Category,
		SubCategory = row.SubCategory,
		Exercise = row.Exercise,
		Sets = row.Sets,
		Reps = row.Reps,
		MaxWeightKg = row.MaxWeightKg,
		VolumeKg = row.VolumeKg,
		ProjectorVersion = row.ProjectorVersion,
		ProjectedAt = projectedAt,
	};

	private static string ToText(HrSource source) => source switch
	{
		HrSource.Strap => "strap",
		HrSource.Optical => "optical",
		HrSource.Unknown => "unknown",
		_ => throw new InvalidOperationException($"Unknown heart rate source {source}."),
	};

	private static FitValues ToValues(FitActivityScalars scalars) => new()
	{
		HrSource = ToText(scalars.HrSource),
		ZoneProfileId = scalars.ZoneProfileId,
		Z1S = scalars.Z1S,
		Z2S = scalars.Z2S,
		Z3S = scalars.Z3S,
		Z4S = scalars.Z4S,
		Z5S = scalars.Z5S,
		DecouplingPercent = scalars.DecouplingPercent,
		Fastest1kS = scalars.Fastest1kS,
		Fastest5kS = scalars.Fastest5kS,
		AvgHrBpm = scalars.AvgHrBpm,
		AvgPowerW = scalars.AvgPowerW,
		WPerBpm = scalars.WPerBpm,
	};

	private static async Task<FitActivityScalars?> ExtractAsync(BlobDbContext? blobs, long activityId, string sha256, HrZoneProfileDto? profile, CancellationToken cancellationToken)
	{
		var blob = (blobs is null ? null : await blobs.ActivityFitBlobs.AsNoTracking().FirstOrDefaultAsync(b => b.ActivityId == activityId, cancellationToken).ConfigureAwait(false))
			?? throw new InvalidOperationException($"Activity {activityId} has no stored FIT file.");

		if (!string.Equals(blob.Sha256, sha256, StringComparison.Ordinal))
		{
			throw new InvalidOperationException($"The stored FIT file of activity {activityId} does not match the hash of its raw row.");
		}

		try
		{
			return FitScalarExtractor.Extract(blob.ZipBytes, profile);
		}
		catch (FitDecodeException ex)
		{
			throw new InvalidOperationException($"The stored FIT file of activity {activityId} cannot be decoded: {ex.Message}", ex);
		}
	}

	// The raw rows are read first (Npgsql has no MARS); the blobs come from the other database, one zip at a time. A stored file that is missing,
	// does not match its hash or cannot be decoded fails the whole run: skipping it would silently drop its zones.
	private async Task<List<ActivityRow>> ProjectAsync(AutonomicsDbContext context, IReadOnlyList<HrZoneProfileDto> profiles, IReadOnlyList<RunClassificationRule> rules, DateOnly? fromDate, DateOnly? toDate, CancellationToken cancellationToken)
	{
		var from = fromDate?.ToDateTime(TimeOnly.MinValue);
		var until = toDate?.AddDays(1).ToDateTime(TimeOnly.MinValue);
		var raw = await context.GarminActivityRaw.AsNoTracking()
			.Where(r => (from == null || r.StartTimeLocal >= from) && (until == null || r.StartTimeLocal < until))
			.OrderBy(r => r.ActivityId)
			.Select(r => new { r.ActivityId, r.StartTimeLocal, r.Meta, r.FitSha256 })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		BlobDbContext? blobs = null;
		try
		{
			var rows = new List<ActivityRow>(raw.Count);
			foreach (var activity in raw)
			{
				FitValues? fit = null;
				int? fitVersion = null;
				if (activity.FitSha256 is not null)
				{
					blobs ??= _blobContextFactory is null ? null : await _blobContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
					var scalars = await ExtractAsync(blobs, activity.ActivityId, activity.FitSha256, HrZones.InForce(profiles, DateOnly.FromDateTime(activity.StartTimeLocal)), cancellationToken).ConfigureAwait(false);
					fit = scalars is null ? null : ToValues(scalars);
					fitVersion = FitActivityScalars.Version;
				}

				rows.Add(ActivityProjector.Project(new ActivityInput(activity.ActivityId, activity.StartTimeLocal, activity.Meta, activity.FitSha256, fitVersion, fit, rules)));
			}

			return rows;
		}
		finally
		{
			if (blobs is not null)
			{
				await blobs.DisposeAsync().ConfigureAwait(false);
			}
		}
	}
}
