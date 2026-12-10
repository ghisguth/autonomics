import type { ReactNode } from "react";

const ZEBRA_ABOVE_ROWS = 10;

/** One column of a {@link DailyTable}; `render` returns the cell content (a `Value` for anything that can be `null`). */
export interface DailyTableColumn<T> {
	readonly key: string;
	/** The header text, with the unit in brackets, `Weight (kg)`. */
	readonly header: string;
	/** Numbers are right aligned with tabular numerals; text is left aligned. */
	readonly numeric?: boolean;
	readonly render: (row: T) => ReactNode;
}

interface DailyTableProps<T> {
	/** The table's accessible name. */
	label: string;
	columns: readonly DailyTableColumn<T>[];
	rows: readonly T[];
	rowKey: (row: T, index: number) => string;
}

/** A day-per-row table, newest day first (rows arrive oldest first): plain header (the page scrolls as a whole), zebra above ten rows, horizontal scroll inside the card. */
export function DailyTable<T>({ label, columns, rows, rowKey }: DailyTableProps<T>) {
	if (rows.length === 0) {
		return <p className="border-hairline bg-surface text-muted rounded-lg border p-6 text-sm">No days to show</p>;
	}

	const zebra = rows.length > ZEBRA_ABOVE_ROWS;
	return (
		<div className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
			<table aria-label={label} className="w-full text-sm [&_td:first-child]:sticky [&_td:first-child]:left-0 [&_td:first-child]:bg-inherit [&_th:first-child]:sticky [&_th:first-child]:left-0">
				<thead>
					<tr>
						{columns.map((column) => (
							<th key={column.key} scope="col" className={`bg-surface text-muted px-3 py-2 font-medium whitespace-nowrap ${column.numeric ? "text-right" : "text-left"}`}>
								{column.header}
							</th>
						))}
					</tr>
				</thead>
				<tbody>
					{[...rows].reverse().map((row, index) => (
						<tr key={rowKey(row, index)} className={`border-hairline bg-surface border-t ${zebra ? "even:bg-surface-muted" : ""}`}>
							{columns.map((column) => (
								<td key={column.key} className={`px-3 py-2 whitespace-nowrap ${column.numeric ? "text-right tabular-nums" : "text-left"}`}>
									{column.render(row)}
								</td>
							))}
						</tr>
					))}
				</tbody>
			</table>
		</div>
	);
}
