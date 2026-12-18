using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace Autonomics.Storage;

/// <summary>EF Core implementation of <see cref="ISettingsStore"/>.</summary>
public sealed class SettingsStore : ISettingsStore
{
	/// <summary>The activities-scope table lock <c>ReprocessService</c> takes and the profile delete takes before reading the profile table, so a delete and a reprocess serialize and a delete never races a projection mid-read.</summary>
	public const string ActivitiesLockSql = "LOCK TABLE activities, strength_sets IN SHARE ROW EXCLUSIVE MODE";

	// The options a bare AddControllers() uses, so the stored jsonb keys equal the wire keys.
	private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;

	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;

	/// <summary>Initializes a new instance of the <see cref="SettingsStore"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="timeProvider">The clock.</param>
	public SettingsStore(IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider)
	{
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
	}

	/// <inheritdoc />
	public async Task<SettingsDto> GetAsync(CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var row = await context.AppSettings.AsNoTracking().SingleOrDefaultAsync(e => e.Id == AppSettingsEntity.SingleRowId, cancellationToken).ConfigureAwait(false);
		return row is null ? new SettingsDto() : ToDto(row);
	}

	/// <inheritdoc />
	public async Task<SettingsDto> ReplaceAsync(SettingsDto settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(settings);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

		// A missing row (an empty in-memory database) is all defaults; the migration seeds it in Postgres.
		var row = await context.AppSettings.SingleOrDefaultAsync(e => e.Id == AppSettingsEntity.SingleRowId, cancellationToken).ConfigureAwait(false);
		if (row is null)
		{
			row = new AppSettingsEntity { Throttle = "{}", RunClassification = "{}", Targets = "{}", Strength = "{}", TrainingCalendar = "{}" };
			context.AppSettings.Add(row);
		}

		row.Throttle = JsonSerializer.Serialize(settings.Throttle, Json);
		row.RunClassification = JsonSerializer.Serialize(settings.RunClassification, Json);
		row.Targets = JsonSerializer.Serialize(settings.Targets, Json);
		row.Strength = JsonSerializer.Serialize(settings.Strength, Json);
		row.TrainingCalendar = JsonSerializer.Serialize(settings.TrainingCalendar, Json);
		row.UpdatedAt = _timeProvider.GetUtcNow();
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return ToDto(row);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<HrZoneProfileDto>> GetHrZoneProfilesAsync(CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await context.HrZoneProfiles.AsNoTracking().OrderByDescending(e => e.ValidFrom).ToListAsync(cancellationToken).ConfigureAwait(false);
		return [.. rows.Select(ToProfileDto)];
	}

	/// <inheritdoc />
	public async Task<HrZoneProfileDto?> AppendHrZoneProfileAsync(HrZoneProfileDto profile, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(profile);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

		// The unique index is the real guard; the check keeps the in-memory provider (no unique index) and the common case off the exception path.
		if (await context.HrZoneProfiles.AnyAsync(e => e.ValidFrom == profile.ValidFrom, cancellationToken).ConfigureAwait(false))
		{
			return null;
		}

		var entity = new HrZoneProfileEntity { ValidFrom = profile.ValidFrom, Method = WireValues.ToText(profile.Method) };
		Apply(entity, profile);
		context.HrZoneProfiles.Add(entity);
		try
		{
			await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
		{
			// Two inserts raced for the same free date; the loser is a conflict like an equal date, never a server error.
			return null;
		}

		return ToProfileDto(entity);
	}

	/// <inheritdoc />
	public async Task<HrZoneProfileDto?> ReplaceHrZoneProfileAsync(DateOnly validFrom, HrZoneProfileDto profile, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(profile);
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

		// An UPDATE of the tracked row, never a remove and add: activities.zone_profile_id references the id.
		var entity = await context.HrZoneProfiles.SingleOrDefaultAsync(e => e.ValidFrom == validFrom, cancellationToken).ConfigureAwait(false);
		if (entity is null)
		{
			return null;
		}

		Apply(entity, profile);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		return ToProfileDto(entity);
	}

	/// <inheritdoc />
	public async Task<bool> DeleteHrZoneProfileAsync(DateOnly validFrom, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		// The shared activities-scope lock; it comes first and the rows are read only after it.
		await context.Database.ExecuteSqlRawAsync(ActivitiesLockSql, cancellationToken).ConfigureAwait(false);
		var entity = await context.HrZoneProfiles.SingleOrDefaultAsync(e => e.ValidFrom == validFrom, cancellationToken).ConfigureAwait(false);
		if (entity is null)
		{
			return false;
		}

		// The foreign key from activities has no ON DELETE, so the referencing rows are released in the same transaction before the profile row goes.
		await context.Activities.Where(e => e.ZoneProfileId == entity.Id).ExecuteUpdateAsync(s => s.SetProperty(e => e.ZoneProfileId, (long?)null), cancellationToken).ConfigureAwait(false);
		context.HrZoneProfiles.Remove(entity);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		return true;
	}

	internal static HrZoneProfileDto ToProfileDto(HrZoneProfileEntity entity) => new()
	{
		Id = entity.Id,
		ValidFrom = entity.ValidFrom,
		Method = WireValues.ParseHrZoneMethod(entity.Method),
		MaxHrBpm = entity.MaxHrBpm,
		RestingHrBpm = entity.RestingHrBpm,
		Z1Floor = entity.Z1Floor,
		Z2Floor = entity.Z2Floor,
		Z3Floor = entity.Z3Floor,
		Z4Floor = entity.Z4Floor,
		Z5Floor = entity.Z5Floor,
		Note = entity.Note,
	};

	private static void Apply(HrZoneProfileEntity entity, HrZoneProfileDto profile)
	{
		entity.MaxHrBpm = profile.MaxHrBpm;
		entity.RestingHrBpm = profile.RestingHrBpm;
		entity.Z1Floor = profile.Z1Floor;
		entity.Z2Floor = profile.Z2Floor;
		entity.Z3Floor = profile.Z3Floor;
		entity.Z4Floor = profile.Z4Floor;
		entity.Z5Floor = profile.Z5Floor;
		entity.Method = WireValues.ToText(profile.Method);
		entity.Note = profile.Note;
	}

	private static SettingsDto ToDto(AppSettingsEntity row) => new()
	{
		Throttle = Read<ThrottleSettings>(row.Throttle, "app_settings.throttle"),
		RunClassification = Read<RunClassificationSettings>(row.RunClassification, "app_settings.run_classification"),
		Targets = Read<TargetSettings>(row.Targets, "app_settings.targets"),
		Strength = Read<StrengthSettings>(row.Strength, "app_settings.strength"),
		TrainingCalendar = Read<TrainingCalendarSettings>(row.TrainingCalendar, "app_settings.training_calendar"),
		UpdatedAt = row.UpdatedAt,
	};

	private static T Read<T>(string json, string column) =>
		JsonSerializer.Deserialize<T>(json, Json) ?? throw new InvalidOperationException($"{column} holds a JSON null.");
}
