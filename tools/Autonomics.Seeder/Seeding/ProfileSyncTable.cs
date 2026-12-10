using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary><c>garmin_profile_raw</c> to <c>garmin/metrics/&lt;kind&gt;.json</c>.</summary>
internal sealed class ProfileSyncTable : ISyncTable
{
	/// <inheritdoc />
	public string Name => "garmin_profile_raw";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name} WHERE source <> 'mock'";

	/// <inheritdoc />
	public string RowsSql => $"SELECT kind, payload::text FROM {Name} WHERE source <> 'mock' ORDER BY kind";

	/// <inheritdoc />
	public Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken) =>
		Task.FromResult(new SyncFile(context.Layout.ProfilePath(reader.GetString(0)), CanonicalJson.ToBytes(reader.GetString(1))));
}
