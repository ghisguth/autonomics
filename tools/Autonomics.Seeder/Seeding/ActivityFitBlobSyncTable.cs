using System.Data;
using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary><c>activity_fit_blobs.zip_bytes</c> to <c>garmin/activities/&lt;id&gt;.zip</c>, the bytes verbatim.</summary>
internal sealed class ActivityFitBlobSyncTable : ISyncTable
{
	/// <inheritdoc />
	public string Name => "activity_fit_blobs";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name} WHERE source <> 'mock'";

	/// <inheritdoc />
	public string RowsSql => $"SELECT activity_id, zip_bytes FROM {Name} WHERE source <> 'mock' ORDER BY activity_id";

	/// <inheritdoc />
	public CommandBehavior Behavior => CommandBehavior.SequentialAccess;

	/// <inheritdoc />
	public string RefusalSql => $"SELECT 'activity ' || activity_id FROM {Name} WHERE source <> 'mock' AND activity_id < 0 ORDER BY activity_id";

	/// <inheritdoc />
	public async Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken)
	{
		var id = reader.GetInt64(0);
		var bytes = await reader.GetFieldValueAsync<byte[]>(1, cancellationToken).ConfigureAwait(false);
		return new SyncFile(context.Layout.ActivityZipPath(id), bytes);
	}
}
