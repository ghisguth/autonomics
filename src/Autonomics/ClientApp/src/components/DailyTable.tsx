import { useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import { ZEBRA_ABOVE_ROWS } from "./zebra";

/** One column of a {@link DailyTable}; `render` returns the cell content (a `Value` for anything that can be `null`). */
export interface DailyTableColumn<T> {
	readonly key: string;
	/** The header text, `Weight`; the unit goes in `unit`, not in brackets. */
	readonly header: string;
	/** The unit, drawn as a muted second header line under the header (`kg`, `steps`). */
	readonly unit?: string;
	/** The raw value of the row; a column whose `value` is null or undefined on every row is hidden and named under the table. The first column and a column without `value` are never hidden. */
	readonly value?: (row: T) => unknown;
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

const EDGE_SLACK = 1;

/** A day-per-row table, newest day first (rows arrive oldest first): plain header (the page scrolls as a whole), zebra above ten rows, horizontal scroll inside the card with a fading right edge while there is more, columns without any value in the range left out and named. */
export function DailyTable<T>({ label, columns, rows, rowKey }: DailyTableProps<T>) {
	const scroller = useRef<HTMLDivElement>(null);
	const [more, setMore] = useState(false);
	const check = useCallback(() => {
		const element = scroller.current;
		setMore(element !== null && element.scrollLeft + element.clientWidth + EDGE_SLACK < element.scrollWidth);
	}, []);
	const hidden = columns.filter((column, index) => index > 0 && column.value !== undefined && rows.every((row) => column.value?.(row) == null));
	const shown = columns.filter((column) => !hidden.includes(column));
	useEffect(() => {
		check();
		window.addEventListener("resize", check);
		const observer = typeof ResizeObserver === "undefined" ? undefined : new ResizeObserver(check);
		if (scroller.current !== null) {
			observer?.observe(scroller.current);
		}

		return () => {
			window.removeEventListener("resize", check);
			observer?.disconnect();
		};
	}, [check, shown.length, rows.length]);

	if (rows.length === 0) {
		return <p className="border-hairline bg-surface text-muted rounded-lg border p-6 text-sm">No days to show</p>;
	}

	const zebra = rows.length > ZEBRA_ABOVE_ROWS;
	return (
		<div className="w-full">
			<div className="relative">
				<div ref={scroller} onScroll={check} className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
					<table aria-label={label} className="w-full text-sm [&_td:first-child]:sticky [&_td:first-child]:left-0 [&_td:first-child]:bg-inherit [&_th:first-child]:sticky [&_th:first-child]:left-0">
						<thead>
							<tr>
								{shown.map((column) => (
									<th key={column.key} scope="col" className={`bg-surface text-muted px-3 py-2 font-medium whitespace-nowrap ${column.numeric ? "text-right" : "text-left"}`}>
										{column.header}
										{column.unit !== undefined && <span className="text-faint block text-xs font-normal">{column.unit}</span>}
									</th>
								))}
							</tr>
						</thead>
						<tbody>
							{[...rows].reverse().map((row, index) => (
								<tr key={rowKey(row, index)} className={`border-hairline bg-surface border-t ${zebra ? "even:bg-surface-muted" : ""}`}>
									{shown.map((column) => (
										<td key={column.key} className={`px-3 py-2 whitespace-nowrap ${column.numeric ? "text-right tabular-nums" : "text-left"}`}>
											{column.render(row)}
										</td>
									))}
								</tr>
							))}
						</tbody>
					</table>
				</div>
				{more && <div data-testid="scroll-fade" aria-hidden="true" className="from-surface pointer-events-none absolute inset-y-px right-px w-10 rounded-r-lg bg-linear-to-l to-transparent" />}
			</div>
			{hidden.length > 0 && <p className="text-muted mt-2 text-xs">Hidden, no data in this range: {hidden.map((column) => column.header).join(", ")}</p>}
		</div>
	);
}
