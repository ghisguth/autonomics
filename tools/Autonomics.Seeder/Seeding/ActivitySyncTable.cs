using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary><c>garmin_activity_raw.meta</c> to <c>garmin/activities/&lt;id&gt;_meta.json</c>.</summary>
internal sealed class ActivitySyncTable : ISyncTable
{
	/// <inheritdoc />
	public string Name => "garmin_activity_raw";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name} WHERE source <> 'mock'";

	/// <inheritdoc />
	public string RowsSql => $"SELECT activity_id, meta::text FROM {Name} WHERE source <> 'mock' ORDER BY activity_id";

	/// <inheritdoc />
	public string RefusalSql => $"SELECT 'activity ' || activity_id FROM {Name} WHERE source <> 'mock' AND activity_id < 0 ORDER BY activity_id";

	/// <inheritdoc />
	public Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken) =>
		Task.FromResult(new SyncFile(context.Layout.ActivityMetaPath(reader.GetInt64(0)), CanonicalJson.ToBytes(reader.GetString(1))));
}
