using System;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Seeder.Data;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>activity_workout_overrides</c> to <c>settings/activity_workout_overrides/&lt;activity_id&gt;.json</c>: every column but
/// the key, with <c>updated_at</c> as a UTC instant in a fixed format, whatever the session time zone. An override on an
/// activity the database holds only as a <c>mock</c> row is never written (DATA-MODEL.md section 6). The files of rows the
/// database no longer holds are removed by the sync, so an override reset through the API does not come back on the next
/// <c>db-seed</c>.
/// </summary>
internal sealed class ActivityWorkoutOverrideSyncTable : ISyncTable
{
	// The mock rule of DATA-MODEL.md section 6, applied to the counts, the rows and the held-file names alike.
	private const string NotMock = "NOT EXISTS (SELECT 1 FROM garmin_activity_raw r WHERE r.activity_id = o.activity_id AND r.source = 'mock')";

	/// <inheritdoc />
	public string Name => "activity_workout_overrides";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name} o WHERE {NotMock}";

	/// <inheritdoc />
	public string RowsSql =>
		$"SELECT o.activity_id, jsonb_build_object('updated_at', to_char(o.updated_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"Z\"'), 'workout_type', o.workout_type)::text FROM {Name} o WHERE {NotMock} ORDER BY o.activity_id";

	/// <inheritdoc />
	public (string Directory, string HeldFileNamesSql, Func<string, bool> RemovableName)? Removal(ArchiveLayout layout) =>
		(layout.ActivityWorkoutOverridesDirectory, $"SELECT o.activity_id::text || '.json' FROM {Name} o WHERE {NotMock}", name => ArchiveLayout.TryParseActivityOverrideName(name, out _));

	/// <inheritdoc />
	public Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken) =>
		Task.FromResult(new SyncFile(context.Layout.ActivityWorkoutOverridePath(reader.GetInt64(0)), CanonicalJson.ToBytes(reader.GetString(1))));
}
