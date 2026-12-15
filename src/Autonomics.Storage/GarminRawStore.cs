using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Storage;

/// <summary>
/// Npgsql implementation of <see cref="IGarminRawStore"/>: every statement sets <c>source</c> to the configured <see cref="SyncSourceOptions.Source"/> and takes
/// <c>fetched_at</c> from the clock. With <c>mock</c>, every <c>DO UPDATE</c> carries a <c>WHERE</c> that lets it touch only a row that is itself <c>mock</c>, so a
/// mock payload never replaces an archive or sync row (decided in the statement, never by a read before it, which would race with the seeder).
/// </summary>
public sealed class GarminRawStore : IGarminRawStore
{
	private const string UpsertDailySql = """
		INSERT INTO garmin_daily_raw (date, endpoint, payload, fetched_at, source) VALUES (@date, @endpoint, @payload, @now, @source)
		ON CONFLICT (date, endpoint) DO UPDATE SET payload = EXCLUDED.payload, fetched_at = EXCLUDED.fetched_at, source = EXCLUDED.source
		WHERE @source <> 'mock' OR garmin_daily_raw.source = 'mock'
		""";

	private const string UpsertProfileSql = """
		INSERT INTO garmin_profile_raw (kind, payload, fetched_at, source) VALUES (@kind, @payload, @now, @source)
		ON CONFLICT (kind) DO UPDATE SET payload = EXCLUDED.payload, fetched_at = EXCLUDED.fetched_at, source = EXCLUDED.source
		WHERE @source <> 'mock' OR garmin_profile_raw.source = 'mock'
		""";

	private const string InsertActivitySql = """
		INSERT INTO garmin_activity_raw (activity_id, meta, fit_sha256, start_time_local, fetched_at, source) VALUES (@id, @meta, @sha, @start, @now, @source)
		ON CONFLICT (activity_id) DO NOTHING
		""";

	private const string UpdateActivitySql = """
		UPDATE garmin_activity_raw AS r SET meta = @meta, start_time_local = @start, fetched_at = @now, source = @source
		FROM (SELECT activity_id, start_time_local FROM garmin_activity_raw WHERE activity_id = @id) AS old
		WHERE r.activity_id = old.activity_id AND r.meta IS DISTINCT FROM @meta AND (@source <> 'mock' OR r.source = 'mock')
		RETURNING old.start_time_local
		""";

	private readonly NpgsqlDataSource _dataSource;
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;
	private readonly string _source;

	/// <summary>Initializes a new instance of the <see cref="GarminRawStore"/> class.</summary>
	/// <param name="dataSource">The main database.</param>
	/// <param name="contextFactory">Creates contexts over the same database, for the reads.</param>
	/// <param name="timeProvider">The clock.</param>
	/// <param name="source">The source every written row carries.</param>
	public GarminRawStore(NpgsqlDataSource dataSource, IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider, IOptions<SyncSourceOptions> source)
	{
		ArgumentNullException.ThrowIfNull(source);
		_source = source.Value.Source;
		_dataSource = dataSource;
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
	}

	/// <inheritdoc />
	public async Task<DateOnly?> GetNewestDailyDateAsync(CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.GarminDailyRaw.AsNoTracking().MaxAsync(e => (DateOnly?)e.Date, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<DateOnly?> GetOldestDailyDateAsync(CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.GarminDailyRaw.AsNoTracking().MinAsync(e => (DateOnly?)e.Date, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<bool> UpsertDailyAsync(DateOnly day, string endpoint, string payload, CancellationToken cancellationToken)
	{
		await using var command = _dataSource.CreateCommand(UpsertDailySql);
		command.Parameters.Add(new NpgsqlParameter<DateOnly>("date", day));
		command.Parameters.Add(new NpgsqlParameter<string>("endpoint", endpoint));
		command.Parameters.Add(new NpgsqlParameter<string>("payload", payload) { NpgsqlDbType = NpgsqlDbType.Jsonb });
		AddCommon(command);
		return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
	}

	/// <inheritdoc />
	public async Task<bool> UpsertProfileAsync(string kind, string payload, CancellationToken cancellationToken)
	{
		await using var command = _dataSource.CreateCommand(UpsertProfileSql);
		command.Parameters.Add(new NpgsqlParameter<string>("kind", kind));
		command.Parameters.Add(new NpgsqlParameter<string>("payload", payload) { NpgsqlDbType = NpgsqlDbType.Jsonb });
		AddCommon(command);
		return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
	}

	/// <inheritdoc />
	public async Task<bool> AnyActivityAsync(CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		return await context.GarminActivityRaw.AsNoTracking().AnyAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc />
	public async Task<IReadOnlySet<long>> GetKnownActivityIdsAsync(IReadOnlyCollection<long> activityIds, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(activityIds);
		var ids = activityIds.ToArray();
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var known = await context.GarminActivityRaw.AsNoTracking().Where(e => ids.Contains(e.ActivityId)).Select(e => e.ActivityId).ToListAsync(cancellationToken).ConfigureAwait(false);
		return known.ToHashSet();
	}

	/// <inheritdoc />
	public async Task<bool> InsertActivityAsync(long activityId, string meta, string? fitSha256, DateTime startTimeLocal, CancellationToken cancellationToken)
	{
		await using var command = _dataSource.CreateCommand(InsertActivitySql);
		command.Parameters.Add(new NpgsqlParameter<long>("id", activityId));
		command.Parameters.Add(new NpgsqlParameter<string>("meta", meta) { NpgsqlDbType = NpgsqlDbType.Jsonb });
		command.Parameters.Add(new NpgsqlParameter("sha", NpgsqlDbType.Text) { Value = (object?)fitSha256 ?? DBNull.Value });
		command.Parameters.Add(new NpgsqlParameter("start", NpgsqlDbType.Timestamp) { Value = startTimeLocal });
		AddCommon(command);
		return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
	}

	/// <inheritdoc />
	public async Task<DateTime?> UpdateActivityMetaAsync(long activityId, string meta, DateTime startTimeLocal, CancellationToken cancellationToken)
	{
		await using var command = _dataSource.CreateCommand(UpdateActivitySql);
		command.Parameters.Add(new NpgsqlParameter<long>("id", activityId));
		command.Parameters.Add(new NpgsqlParameter<string>("meta", meta) { NpgsqlDbType = NpgsqlDbType.Jsonb });
		command.Parameters.Add(new NpgsqlParameter("start", NpgsqlDbType.Timestamp) { Value = startTimeLocal });
		AddCommon(command);
		var old = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
		return old is DateTime start ? start : null;
	}

	private void AddCommon(NpgsqlCommand command)
	{
		command.Parameters.Add(new NpgsqlParameter<DateTimeOffset>("now", _timeProvider.GetUtcNow()));
		command.Parameters.Add(new NpgsqlParameter<string>("source", _source));
	}
}
