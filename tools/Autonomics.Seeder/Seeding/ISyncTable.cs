using System.Data;
using System.Threading;
using System.Threading.Tasks;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>One raw table that a <see cref="Commands.SyncCommand"/> writes back to the archive, one file per row.</summary>
internal interface ISyncTable
{
	/// <summary>Gets the table name (also the first column of the printed table).</summary>
	string Name { get; }

	/// <summary>Gets the SQL that counts the table's rows.</summary>
	string CountSql { get; }

	/// <summary>Gets the SQL that selects the rows to write, in a stable order.</summary>
	string RowsSql { get; }

	/// <summary>Gets how the rows are read: sequential for a table of large values.</summary>
	CommandBehavior Behavior => CommandBehavior.Default;

	/// <summary>Gets the SQL that returns one text label per row whose file would not seed back, or <see langword="null"/> when every row does.</summary>
	string? RefusalSql => null;

	/// <summary>Builds the file of the reader's current row.</summary>
	/// <param name="reader">A reader over <see cref="RowsSql"/>, positioned on a row.</param>
	/// <param name="context">The run's context.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The file.</returns>
	Task<SyncFile> ReadAsync(NpgsqlDataReader reader, SyncContext context, CancellationToken cancellationToken);
}
