using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// A raw table keyed on its natural key, upserted from the archive. A row is rewritten only when its payload differs
/// (compared as jsonb or text in SQL, never as C# text), so a second run changes nothing, not even <c>fetched_at</c>.
/// A row synced from Garmin (<c>source = 'sync'</c>) is never overwritten: it is newer than any archive file. A row the local mock sync wrote
/// (<c>source = 'mock'</c>) is always replaced, even when its payload equals the archive file, so it is retagged <c>archive</c>.
/// </summary>
internal abstract class RawTable : ISeedTable
{
	private readonly string[] _keys;
	private readonly string[] _columns;
	private readonly string[] _compare;

	/// <summary>Initializes a new instance of the <see cref="RawTable"/> class.</summary>
	/// <param name="name">The table.</param>
	/// <param name="stagingColumns">The staging table's column definitions: the key, then <paramref name="columns"/>.</param>
	/// <param name="keys">The primary key columns.</param>
	/// <param name="columns">The non-key columns the archive provides.</param>
	/// <param name="compare">The columns whose change makes a row an update.</param>
	protected RawTable(string name, string stagingColumns, string[] keys, string[] columns, string[] compare)
	{
		Name = name;
		StagingSql = $"CREATE TEMP TABLE stage_{name} ({stagingColumns}) ON COMMIT DROP";
		_keys = keys;
		_columns = columns;
		_compare = compare;
	}

	/// <inheritdoc />
	public string Name { get; }

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string StagingSql { get; }

	/// <inheritdoc />
	public string ClassifySql => SeedSql.Classify(Name, Stage, _keys, _compare, "t.source = 'sync'", "t.source = 'mock'");

	/// <inheritdoc />
	public string MergeSql
	{
		get
		{
			var all = string.Join(", ", _keys.Concat(_columns));
			var sets = string.Join(", ", _columns.Select(c => $"{c} = excluded.{c}").Append("fetched_at = excluded.fetched_at").Append("source = excluded.source"));
			var changed = $"({string.Join(", ", _compare.Select(c => $"{Name}.{c}"))}) IS DISTINCT FROM ({string.Join(", ", _compare.Select(c => $"excluded.{c}"))})";
			return $"INSERT INTO {Name} ({all}, fetched_at, source) SELECT {all}, @now, 'archive' FROM {Stage} ON CONFLICT ({string.Join(", ", _keys)}) DO UPDATE SET {sets} WHERE {Name}.source <> 'sync' AND ({changed} OR {Name}.source = 'mock')";
		}
	}

	/// <summary>Gets the staging table's name.</summary>
	protected string Stage => $"stage_{Name}";

	/// <inheritdoc />
	public string KeptReason(long kept) => $"{Format.Count(kept)} sync {(kept == 1 ? "row" : "rows")} kept";

	/// <inheritdoc />
	public abstract int Total(ArchiveListing listing);

	/// <inheritdoc />
	public abstract Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken);
}
