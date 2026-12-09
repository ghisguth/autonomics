using System.Collections.Generic;
using System.Linq;

namespace Autonomics.Seeder.Seeding;

/// <summary>SQL shared by the seed tables.</summary>
internal static class SeedSql
{
	/// <summary>Builds the query that classifies staged rows against the table: inserted, updated, unchanged.</summary>
	/// <param name="table">The table.</param>
	/// <param name="stage">The staging table.</param>
	/// <param name="keys">The key columns.</param>
	/// <param name="compare">The columns whose change is an update; none for an insert-only table.</param>
	/// <returns>The SQL; one row of three counts.</returns>
	public static string Classify(string table, string stage, IReadOnlyList<string> keys, IReadOnlyList<string> compare)
	{
		var join = string.Join(" AND ", keys.Select(k => $"t.{k} = s.{k}"));
		var changed = compare.Count == 0
			? "false"
			: $"({string.Join(", ", compare.Select(c => $"t.{c}"))}) IS DISTINCT FROM ({string.Join(", ", compare.Select(c => $"s.{c}"))})";
		return $"SELECT count(*) FILTER (WHERE t.{keys[0]} IS NULL), count(*) FILTER (WHERE t.{keys[0]} IS NOT NULL AND {changed}), count(*) FILTER (WHERE t.{keys[0]} IS NOT NULL AND NOT ({changed})) FROM {stage} s LEFT JOIN {table} t ON {join}";
	}
}
