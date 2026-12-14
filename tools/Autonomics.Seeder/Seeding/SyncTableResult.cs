namespace Autonomics.Seeder.Seeding;

/// <summary>What a sync run did (or, in a dry run, would do) for one table.</summary>
/// <param name="Table">The table.</param>
/// <param name="Rows">The rows in the table.</param>
/// <param name="Written">The files written, new or changed.</param>
/// <param name="Unchanged">The files already in the archive with these bytes.</param>
/// <param name="Removed">The archive files of rows the database no longer holds, removed (or, in a dry run, that would be).</param>
internal sealed record SyncTableResult(string Table, long Rows, long Written, long Unchanged, long Removed);
