using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Seeder.Data;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>day_tags</c> to <c>settings/day_tags/&lt;date&gt;.json</c>: one file per tagged day holding <c>{"tags": [...]}</c>
/// sorted ordinally (<c>ORDER BY tag</c>, matching the primary key). The files of dates the database no longer holds are
/// removed by the sync, so a cleared day does not come back on the next <c>db-seed</c>.
/// </summary>
internal sealed class DayTagSyncTable : ISyncTable
{
	/// <inheritdoc />
	public string Name => "day_tags";

	/// <inheritdoc />
	// Count distinct dates so the progress bar and Rows column match the one-file-per-day output.
	public string CountSql => $"SELECT count(DISTINCT date) FROM {Name}";

	/// <inheritdoc />
	public string RowsSql =>
		$"SELECT to_char(date, 'YYYY-MM-DD'), jsonb_build_object('tags', jsonb_agg(tag ORDER BY tag))::text FROM {Name} GROUP BY date ORDER BY date";

	/// <inheritdoc />
	public (string Directory, string HeldFileNamesSql, Func<string, bool> RemovableName)? Removal(ArchiveLayout layout) =>
		(layout.DayTagsDirectory, $"SELECT DISTINCT to_char(date, 'YYYY-MM-DD') || '.json' FROM {Name}", name => ArchiveLayout.TryParseDailyName(name, out _));

	/// <inheritdoc />
	public Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken)
	{
		var date = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture);
		return Task.FromResult(new SyncFile(context.Layout.DayTagPath(date), CanonicalJson.ToBytes(reader.GetString(1))));
	}
}
