using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>hr_zone_profiles</c> to <c>settings/hr_zone_profiles/&lt;valid_from&gt;.json</c>: every column but <c>id</c> (ids differ
/// after a re-seed) and <c>valid_from</c> (the file name), with a null note kept as null.
/// </summary>
internal sealed class HrZoneProfileSyncTable : ISyncTable
{
	/// <inheritdoc />
	public string Name => "hr_zone_profiles";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string RowsSql => $"SELECT to_char(valid_from, 'YYYY-MM-DD'), (to_jsonb(p) - 'id' - 'valid_from')::text FROM {Name} p ORDER BY valid_from";

	/// <inheritdoc />
	public Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken)
	{
		var validFrom = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
		return Task.FromResult(new SyncFile(context.Layout.HrZoneProfilePath(validFrom), CanonicalJson.ToBytes(reader.GetString(1))));
	}
}
