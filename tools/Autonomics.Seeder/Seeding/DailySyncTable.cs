using System;
using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary><c>garmin_daily_raw</c> to <c>garmin/metrics/&lt;endpoint&gt;/&lt;date&gt;.json</c>; rows of the local mock sync (<c>source = 'mock'</c>) are never written.</summary>
internal sealed class DailySyncTable : ISyncTable
{
	/// <inheritdoc />
	public string Name => "garmin_daily_raw";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name} WHERE source <> 'mock'";

	/// <inheritdoc />
	public string RowsSql => $"SELECT date, endpoint, payload::text FROM {Name} WHERE source <> 'mock' ORDER BY date, endpoint";

	/// <inheritdoc />
	public async Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken)
	{
		var date = await reader.GetFieldValueAsync<DateOnly>(0, cancellationToken).ConfigureAwait(false);
		return new SyncFile(context.Layout.DailyPath(reader.GetString(1), date), CanonicalJson.ToBytes(reader.GetString(2)));
	}
}
