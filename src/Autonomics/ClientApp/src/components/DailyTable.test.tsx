import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { DailyTable, type DailyTableColumn } from "./DailyTable";
import { Value } from "./Value";

interface Row {
	date: string;
	value: number | null;
}

const columns: DailyTableColumn<Row>[] = [
	{ key: "date", header: "Date", render: (row) => row.date },
	{ key: "value", header: "Weight (kg)", numeric: true, render: (row) => <Value value={row.value} format={(v) => v.toFixed(1)} /> },
];
const rowKey = (row: Row, index: number) => `${row.date}-${index}`;

function rows(count: number): Row[] {
	return Array.from({ length: count }, (_, i) => ({ date: `2026-08-${String(i + 1).padStart(2, "0")}`, value: i === 0 ? null : 80 + i }));
}

describe("DailyTable", () => {
	// Class only: jsdom has no layout; the browser evidence of M1.37 is the proof.
	it("pins the date column with an opaque background that follows the zebra", () => {
		render(<DailyTable label="Days" columns={columns} rows={rows(12)} rowKey={rowKey} />);

		const table = screen.getByRole("table", { name: "Days" });
		expect(table).toHaveClass("[&_th:first-child]:sticky", "[&_th:first-child]:left-0", "[&_td:first-child]:sticky", "[&_td:first-child]:left-0", "[&_td:first-child]:bg-inherit");
		const body = within(table).getAllByRole("row").slice(1);
		for (const row of body) {
			expect(row).toHaveClass("bg-surface");
		}
		expect(body[1]).toHaveClass("even:bg-surface-muted");
	});

	it("lists the rows newest first and leaves the given array alone", () => {
		const input = rows(3);
		const { rerender } = render(<DailyTable label="Daily" columns={columns} rows={input} rowKey={rowKey} />);
		rerender(<DailyTable label="Daily" columns={columns} rows={input} rowKey={rowKey} />);

		const body = within(screen.getByRole("table")).getAllByRole("row").slice(1);
		expect(body.map((row) => within(row).getAllByRole("cell")[0].textContent)).toEqual(["2026-08-03", "2026-08-02", "2026-08-01"]);
		expect(input.map((row) => row.date)).toEqual(["2026-08-01", "2026-08-02", "2026-08-03"]);
	});

	it("shows headers, right-aligned numerals and a dash with a tooltip for null", () => {
		render(<DailyTable label="Daily" columns={columns} rows={rows(2)} rowKey={rowKey} />);

		const table = screen.getByRole("table", { name: "Daily" });
		expect(within(table).getByRole("columnheader", { name: "Weight (kg)" })).toHaveClass("text-right");
		const dash = within(table).getByText("—");
		expect(dash).toHaveAttribute("title", "No data in this range");
		expect(dash.closest("td")).toHaveClass("tabular-nums", "text-right");
		expect(within(table).getByText("81.0")).toBeInTheDocument();
	});

	it("zebra-stripes only above ten rows and scrolls inside the card", () => {
		const { rerender } = render(<DailyTable label="Daily" columns={columns} rows={rows(10)} rowKey={rowKey} />);
		expect(screen.getByRole("table", { name: "Daily" }).closest("div")).toHaveClass("overflow-x-auto");
		expect(within(screen.getByRole("table")).getAllByRole("row")[1]).not.toHaveClass("even:bg-surface-muted");

		rerender(<DailyTable label="Daily" columns={columns} rows={rows(11)} rowKey={rowKey} />);

		expect(within(screen.getByRole("table")).getAllByRole("row")[1]).toHaveClass("even:bg-surface-muted");
	});

	it("says so when there are no rows", () => {
		render(<DailyTable label="Daily" columns={columns} rows={[]} rowKey={rowKey} />);

		expect(screen.getByText("No days to show")).toBeInTheDocument();
	});
});
