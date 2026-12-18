using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Seeder.Data;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>hr_zone_profiles</c> to <c>settings/hr_zone_profiles/&lt;valid_from&gt;.json</c>: every column but <c>id</c> (ids differ
/// after a re-seed) and <c>valid_from</c> (the file name), with a null note kept as null. The files of rows the database no
/// longer holds are removed by the sync, so a profile deleted through the API does not come back on the next <c>db-seed</c>.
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
	public (string Directory, string HeldFileNamesSql, Func<string, bool> RemovableName)? Removal(ArchiveLayout layout) =>
		(layout.HrZoneProfilesDirectory, $"SELECT to_char(valid_from, 'YYYY-MM-DD') || '.json' FROM {Name}", name => ArchiveLayout.TryParseDailyName(name, out _));

	/// <inheritdoc />
	public Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken)
	{
		var validFrom = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
		return Task.FromResult(new SyncFile(context.Layout.HrZoneProfilePath(validFrom), CanonicalJson.ToBytes(reader.GetString(1))));
	}
}
