using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

namespace Autonomics.Seeder.Seeding;

/// <summary>One raw table that a <see cref="Commands.SeedCommand"/> loads from the archive.</summary>
internal interface ISeedTable
{
	/// <summary>Gets the table name (also the first column of the printed table).</summary>
	string Name { get; }

	/// <summary>Gets the SQL that counts the table's rows.</summary>
	string CountSql { get; }

	/// <summary>Gets the SQL that creates the staging table (dropped when the transaction ends).</summary>
	string StagingSql { get; }

	/// <summary>Gets the SQL that counts what the merge would do to the staged rows: inserted, updated, kept, unchanged.</summary>
	string ClassifySql { get; }

	/// <summary>Gets the SQL that merges the staged rows into the table; it takes the instant as <c>@now</c>.</summary>
	string MergeSql { get; }

	/// <summary>Gets a line to print after the table about what the archive holds, or <see langword="null"/>.</summary>
	/// <param name="listing">The archive listing.</param>
	/// <returns>The note, or <see langword="null"/> when there is nothing to say.</returns>
	string? Note(ArchiveListing listing) => null;

	/// <summary>Gets why the table keeps rows the archive differs on, printed under the table when any were kept.</summary>
	/// <param name="kept">How many rows were kept.</param>
	/// <returns>The reason.</returns>
	string KeptReason(long kept) => $"{kept} row(s) kept";

	/// <summary>Gets how many rows <see cref="StageAsync"/> will stage.</summary>
	/// <param name="listing">The archive listing.</param>
	/// <returns>The row count, the progress total.</returns>
	int Total(ArchiveListing listing);

	/// <summary>Copies the archive's rows into the staging table.</summary>
	/// <param name="connection">The open connection, inside the run's transaction.</param>
	/// <param name="layout">The archive layout, for display paths.</param>
	/// <param name="listing">The archive listing.</param>
	/// <param name="progress">Advanced once per staged row.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>A task that completes when every row is staged.</returns>
	/// <exception cref="ArchiveInvalidException">When a file's content is not valid.</exception>
	Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken);
}
