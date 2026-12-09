using System.Collections.Generic;
using System.Linq;

using Autonomics.Console;

namespace Autonomics.Seeder.Commands;

/// <summary>The boxed table of per-table counts that <c>seed</c> and <c>sync</c> print.</summary>
internal static class ResultTable
{
	private const int NameWidth = 21;
	private const int NumberWidth = 10;

	/// <summary>Formats a plain count, right-aligned to the column.</summary>
	/// <param name="count">The count.</param>
	/// <returns>The cell.</returns>
	public static string Count(long count) => Format.Count(count).PadLeft(NumberWidth);

	/// <summary>Formats a change count, right-aligned and coloured.</summary>
	/// <param name="delta">The count.</param>
	/// <returns>The cell.</returns>
	public static string Delta(long delta) => Format.Delta(delta, NumberWidth);

	/// <summary>Prints the table.</summary>
	/// <param name="console">The console.</param>
	/// <param name="headers">The headers of the number columns (the first column is the table name).</param>
	/// <param name="rows">One row per table: its name and its already formatted cells.</param>
	public static void Print(IRichConsole console, IReadOnlyList<string> headers, IEnumerable<(string Table, IReadOnlyList<string> Cells)> rows)
	{
		console.WriteLine(Rule("┌", "┬", "┐", headers.Count));
		console.WriteLine($"│ {Bold("Table", NameWidth, right: false)} │ {string.Join(" │ ", headers.Select(h => Bold(h, NumberWidth, right: true)))} │");
		console.WriteLine(Rule("├", "┼", "┤", headers.Count));
		foreach (var (table, cells) in rows)
		{
			console.WriteLine($"│ {table,-NameWidth} │ {string.Join(" │ ", cells)} │");
		}

		console.WriteLine(Rule("└", "┴", "┘", headers.Count));
	}

	private static string Rule(string left, string middle, string right, int columns)
	{
		var number = $"{middle}{new string('─', NumberWidth + 2)}";
		return $"{left}{new string('─', NameWidth + 2)}{string.Concat(Enumerable.Repeat(number, columns))}{right}";
	}

	private static string Bold(string text, int width, bool right) =>
		$"{AnsiColor.Bold}{(right ? text.PadLeft(width) : text.PadRight(width))}{AnsiColor.Reset}";
}
