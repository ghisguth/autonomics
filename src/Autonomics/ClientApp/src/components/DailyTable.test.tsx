import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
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

describe("DailyTable unit line, hidden columns and scroll fade", () => {
	interface Day {
		date: string;
		steps: number | null;
		sleep: number | null;
	}

	const days: Day[] = [
		{ date: "2026-08-01", steps: 8000, sleep: null },
		{ date: "2026-08-02", steps: null, sleep: null },
	];
	const wide: DailyTableColumn<Day>[] = [
		{ key: "date", header: "Date", value: () => null, render: (row) => row.date },
		{ key: "steps", header: "Steps", unit: "steps", numeric: true, value: (row) => row.steps, render: (row) => <Value value={row.steps} format={String} /> },
		{ key: "sleep", header: "Sleep", unit: "h", numeric: true, value: (row) => row.sleep, render: (row) => <Value value={row.sleep} format={String} /> },
		{ key: "note", header: "Note", render: () => "ok" },
	];
	const dayKey = (row: Day) => row.date;

	afterEach(() => {
		vi.restoreAllMocks();
	});

	it("draws the unit as a muted second header line, never in brackets", () => {
		render(<DailyTable label="Days" columns={wide} rows={days} rowKey={dayKey} />);

		const header = screen.getByRole("columnheader", { name: /Steps/ });
		const unit = within(header).getByText("steps");
		expect(unit).toHaveClass("text-xs", "text-faint");
		expect(header.textContent).toBe("Stepssteps");
		expect(within(header).getByText("Steps")).not.toBe(unit);
	});

	it("hides a column that is empty on every row and names it in a footnote, but never the first or an unvalued one", () => {
		render(<DailyTable label="Days" columns={wide} rows={days} rowKey={dayKey} />);

		const headers = screen.getAllByRole("columnheader").map((header) => header.textContent);
		expect(headers).toEqual(["Date", "Stepssteps", "Note"]);
		expect(screen.getByText("Hidden, no data in this range: Sleep")).toHaveClass("text-muted", "text-xs");
	});

	it("shows a column once any row has a value and then has no footnote", () => {
		render(<DailyTable label="Days" columns={wide} rows={[...days, { date: "2026-08-03", steps: 1, sleep: 7 }]} rowKey={dayKey} />);

		expect(screen.getAllByRole("columnheader")).toHaveLength(4);
		expect(screen.queryByText(/^Hidden/)).not.toBeInTheDocument();
	});

	it("keeps callers that pass no value or unit as they are", () => {
		render(<DailyTable label="Days" columns={columns} rows={rows(2)} rowKey={rowKey} />);

		expect(screen.getAllByRole("columnheader").map((header) => header.textContent)).toEqual(["Date", "Weight (kg)"]);
		expect(screen.queryByText(/^Hidden/)).not.toBeInTheDocument();
	});

	describe("right edge fade", () => {
		const size = (scrollWidth: number, clientWidth: number) => {
			vi.spyOn(HTMLElement.prototype, "scrollWidth", "get").mockReturnValue(scrollWidth);
			vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(clientWidth);
		};
		const scroller = () => screen.getByRole("table", { name: "Days" }).closest("div") as HTMLElement;

		it("fades while there is more to scroll to, and stops at the end", () => {
			size(500, 300);
			render(<DailyTable label="Days" columns={wide} rows={days} rowKey={dayKey} />);

			const fade = screen.getByTestId("scroll-fade");
			expect(fade).toHaveClass("pointer-events-none", "from-surface");
			expect(fade).toHaveAttribute("aria-hidden", "true");
			scroller().scrollLeft = 200;
			fireEvent.scroll(scroller());

			expect(screen.queryByTestId("scroll-fade")).not.toBeInTheDocument();
		});

		it("has no fade when everything fits, and gains one when the window shrinks", () => {
			size(300, 300);
			render(<DailyTable label="Days" columns={wide} rows={days} rowKey={dayKey} />);
			expect(screen.queryByTestId("scroll-fade")).not.toBeInTheDocument();

			size(500, 300);
			act(() => {
				window.dispatchEvent(new Event("resize"));
			});

			expect(screen.getByTestId("scroll-fade")).toBeInTheDocument();
		});
	});
});
