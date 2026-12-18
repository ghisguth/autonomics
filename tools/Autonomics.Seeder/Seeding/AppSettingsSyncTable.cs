using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>app_settings</c> to <c>settings/app_settings.json</c>: the five sections as stored and <c>updated_at</c> as a UTC
/// instant in a fixed format, whatever the session time zone. A row nobody has saved yet (<c>updated_at</c> null) writes
/// no file, so a later seed never applies defaults as if they were settings.
/// </summary>
internal sealed class AppSettingsSyncTable : ISyncTable
{
	/// <inheritdoc />
	public string Name => "app_settings";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name} WHERE updated_at IS NOT NULL";

	/// <inheritdoc />
	public string RowsSql =>
		$"SELECT jsonb_build_object('throttle', throttle, 'run_classification', run_classification, 'targets', targets, 'strength', strength, 'training_calendar', training_calendar, 'updated_at', to_char(updated_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"Z\"'))::text FROM {Name} WHERE updated_at IS NOT NULL ORDER BY id";

	/// <inheritdoc />
	public Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken) =>
		Task.FromResult(new SyncFile(context.Layout.AppSettingsPath, CanonicalJson.ToBytes(reader.GetString(0))));
}
