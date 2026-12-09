using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>fitindex_uploads.raw_csv</c> to <c>fitindex/&lt;neutral name&gt;</c>: the stored text as UTF-8, its BOM kept, nothing
/// added. A CSV whose bytes the archive already holds under another name (the seeded originals) is not written again.
/// The refusal list names rows by the start of their hash, never by file name.
/// </summary>
internal sealed class FitIndexSyncTable : ISyncTable
{
	private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

	/// <inheritdoc />
	public string Name => "fitindex_uploads";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string RowsSql => $"SELECT filename, raw_csv, sha256 FROM {Name} ORDER BY id";

	/// <inheritdoc />
	public string RefusalSql => $"SELECT 'fitindex_uploads ' || left(sha256, 12) FROM {Name} WHERE filename !~ '^[A-Za-z0-9][A-Za-z0-9._-]*[.]csv$' ORDER BY id";

	/// <inheritdoc />
	public Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken)
	{
		var bytes = Utf8.GetBytes(reader.GetString(1));
		return Task.FromResult(new SyncFile(context.Layout.FitIndexPath(reader.GetString(0)), bytes, context.HoldsFitIndex(reader.GetString(2))));
	}
}
