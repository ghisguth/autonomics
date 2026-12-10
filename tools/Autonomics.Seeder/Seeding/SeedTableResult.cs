namespace Autonomics.Seeder.Seeding;

/// <summary>What a seed run did (or, in a dry run, would do) to one table.</summary>
/// <param name="Table">The table.</param>
/// <param name="Before">The rows before the run.</param>
/// <param name="Inserted">The rows the archive adds.</param>
/// <param name="Updated">The rows whose payload the archive changes.</param>
/// <param name="KeptSync">The rows the archive differs on but a synced row keeps.</param>
/// <param name="Unchanged">The rows the archive holds that the table already has.</param>
/// <param name="After">The rows after the run.</param>
internal sealed record SeedTableResult(string Table, long Before, long Inserted, long Updated, long KeptSync, long Unchanged, long After);
