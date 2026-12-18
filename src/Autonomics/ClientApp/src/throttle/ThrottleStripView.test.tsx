import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { ThrottleDayDto } from "../api/types";
import { ThrottleStripView } from "./ThrottleStripView";
import { greenDay, hrvFalling, redDay, shortSleep, signal, unknownDay } from "./testFixtures";

/** A sleep verdict of fired although the value is above the threshold: the strip must draw the verdict, not the numbers. */
const firedAboveThreshold: ThrottleDayDto = {
	...redDay,
	date: "2026-10-18",
	condition: "red",
	hrv: signal("clear", { value: 50, threshold: 44 }),
	sleep: signal("fired", { value: 90, threshold: 70 }),
	readiness: signal("fired", { value: 80, threshold: 50 }),
};

function rowText(row: HTMLElement): (string | null)[] {
	return [
		within(row).getByRole("rowheader").textContent,
		...within(row)
			.getAllByRole("cell")
			.map((cell) => cell.textContent),
	];
}

const shortSleepGreen: ThrottleDayDto = {
	...greenDay,
	date: "2026-10-19",
	shortSleep: shortSleep("fired", { shortestSleepS: 15000, nightsInWindow: 2 }),
};

/** `count` consecutive green days from `start`, counted in UTC like the component reads them. */
function rangeDays(start: string, count: number): ThrottleDayDto[] {
	const [year, month, date] = start.split("-").map(Number);
	return Array.from({ length: count }, (_, offset) => ({ ...greenDay, date: new Date(Date.UTC(year, month - 1, date + offset)).toISOString().slice(0, 10) }));
}

const days = [greenDay, redDay, unknownDay, firedAboveThreshold, shortSleepGreen];
const onSelectDay = vi.fn();

describe("ThrottleStripView", () => {
	it("lists a row per day in order in the screen-reader table", () => {
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={onSelectDay} />);

		const table = screen.getByRole("table", { name: "Readiness Throttle by day" });
		expect(table).not.toHaveClass("sr-only");
		expect(table.parentElement).toHaveClass("sr-only");
		const rows = within(table).getAllByRole("row");
		expect(rows).toHaveLength(days.length + 1);
		expect(rowText(rows[1])).toEqual(["Thu, Oct 15", "Green", "Clear", "Clear", "Clear", "Clear", "Clear", "None"]);
		expect(rowText(rows[2])).toEqual(["Fri, Oct 16", "Red", "Fired", "Clear", "Clear", "Clear", "Clear", "None"]);
		expect(rowText(rows[3])).toEqual(["Sat, Oct 17", "Unknown", "No data", "No data", "No data", "No data", "No data", "None"]);
		expect(rowText(rows[4])).toEqual(["Sun, Oct 18", "Red", "Clear", "Fired", "Fired", "Clear", "Clear", "None"]);
		expect(rowText(rows[5])).toEqual(["Mon, Oct 19", "Green", "Clear", "Clear", "Clear", "Fired", "Clear", "None"]);
	});

	it("draws the HRV falling row from its verdict and names the column in the screen-reader table", () => {
		const fallingGreen: ThrottleDayDto = {
			...shortSleepGreen,
			date: "2026-10-20",
			shortSleep: shortSleep("clear", { shortestSleepS: 23400, nightsInWindow: 2 }),
			hrvFalling: hrvFalling("fired", { previousValue: 55, dropThreshold: 3.4, lastNightMs: 40 }),
		};

		render(<ThrottleStripView days={[fallingGreen]} selectedDate={null} onSelectDay={onSelectDay} />);

		expect(screen.getByTitle("Tue, Oct 20: Green; HRV falling fired")).toBeInTheDocument();
		expect(screen.getByTitle("Tue, Oct 20, HRV falling: Fired")).toHaveClass("bg-bad/80", "dark:bg-bad");
		const table = screen.getByRole("table", { name: "Readiness Throttle by day" });
		const headers = within(table)
			.getAllByRole("columnheader")
			.map((cell) => cell.textContent);
		expect(headers).toEqual(["Date", "Condition", "HRV", "Sleep", "Readiness", "Short sleep", "HRV falling", "Tags"]);
		expect(rowText(within(table).getAllByRole("row")[1])).toEqual(["Tue, Oct 20", "Green", "Clear", "Clear", "Clear", "Clear", "Fired", "None"]);
	});

	it("draws a Tags row with a titled marker per tagged day and lists the tags in the screen-reader table", () => {
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={onSelectDay} tags={[{ date: "2026-10-16", tags: ["illness", "travel"] }]} />);

		expect(screen.getByTitle("Fri, Oct 16: Illness, Travel")).toHaveClass("bg-muted");
		const cells = Array.from(screen.getByTestId("strip-grid").children[6].children[1].children);
		expect(cells).toHaveLength(5);
		expect(cells.filter((cell) => cell.classList.contains("bg-muted"))).toHaveLength(1);
		expect(cells.indexOf(screen.getByTitle("Fri, Oct 16: Illness, Travel"))).toBe(1);

		const table = screen.getByRole("table", { name: "Readiness Throttle by day" });
		const rows = within(table).getAllByRole("row");
		expect(rowText(rows[1])).toEqual(["Thu, Oct 15", "Green", "Clear", "Clear", "Clear", "Clear", "Clear", "None"]);
		expect(rowText(rows[2])).toEqual(["Fri, Oct 16", "Red", "Fired", "Clear", "Clear", "Clear", "Clear", "Illness, Travel"]);
		expect(screen.getByText("Tagged day")).toBeInTheDocument();
	});

	it("counts the conditions and no longer names only the first and last day", () => {
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={onSelectDay} />);

		expect(screen.getByText("5 days: 2 Green, 2 Red, 1 Unknown")).toBeInTheDocument();
		expect(screen.queryByTestId("strip-first")).not.toBeInTheDocument();
		expect(screen.queryByTestId("strip-last")).not.toBeInTheDocument();
		expect(screen.queryAllByTestId("month-tick")).toHaveLength(0);
	});

	it("labels the 1st of each month in range, under that day's cell", () => {
		render(<ThrottleStripView days={rangeDays("2026-09-20", 52)} selectedDate={null} onSelectDay={onSelectDay} />);

		const ticks = screen.getAllByTestId("month-tick");
		expect(ticks.map((tick) => tick.textContent)).toEqual(["Oct", "Nov"]);
		const cells = Array.from(screen.getByTestId("month-axis").children[1].children);
		expect(cells.indexOf(ticks[0].parentElement!)).toBe(11);
		expect(cells.indexOf(ticks[1].parentElement!)).toBe(42);
	});

	it("labels a range that starts on the 1st with that month", () => {
		render(<ThrottleStripView days={rangeDays("2026-11-01", 3)} selectedDate={null} onSelectDay={onSelectDay} />);

		expect(screen.getAllByTestId("month-tick").map((tick) => tick.textContent)).toEqual(["Nov"]);
	});

	it("keeps a year of month labels from crowding a phone by hiding every other one there", () => {
		render(<ThrottleStripView days={rangeDays("2025-12-15", 365)} selectedDate={null} onSelectDay={onSelectDay} />);

		const ticks = screen.getAllByTestId("month-tick");
		expect(ticks).toHaveLength(12);
		expect(ticks.filter((tick) => tick.classList.contains("max-sm:hidden"))).toHaveLength(6);
		expect(ticks[0]).not.toHaveClass("max-sm:hidden");
	});

	it("shows the year on a January tick of a multi-year range", () => {
		render(<ThrottleStripView days={rangeDays("2025-01-01", 800)} selectedDate={null} onSelectDay={onSelectDay} />);

		const labels = screen.getAllByTestId("month-tick").map((tick) => tick.textContent);
		expect(labels).toContain("Jan '25");
		expect(labels).toContain("Jan '26");
		expect(labels).toContain("Jan '27");
		expect(labels.filter((label) => label === "Feb")).toHaveLength(3);
	});

	// passes-at-base: a single-year range's January tick reads plain "Jan" with no year
	it("shows plain January with no year in a single-year range", () => {
		render(<ThrottleStripView days={rangeDays("2026-01-01", 365)} selectedDate={null} onSelectDay={onSelectDay} />);

		const labels = screen.getAllByTestId("month-tick").map((tick) => tick.textContent);
		expect(labels[0]).toBe("Jan");
		expect(labels).not.toContain("Jan '26");
	});

	it("draws a divider before each Monday cell in every row but the Tags row, from a range that starts mid-week", () => {
		render(<ThrottleStripView days={rangeDays("2026-10-15", 12)} selectedDate={null} onSelectDay={onSelectDay} />);

		const grid = screen.getByTestId("strip-grid");
		const rows = Array.from(grid.children).slice(0, 7);
		expect(rows).toHaveLength(7);
		// The Condition row and the five signal rows navigate by Monday; the Tags row shows tag presence and draws no ticks (M6.55).
		for (const row of rows.slice(0, 6)) {
			const cells = Array.from(row.children[1].children);
			const dividers = cells.flatMap((cell, index) => (cell.classList.contains("before:bg-hairline-strong") ? [index] : []));
			expect(dividers).toEqual([4, 11]);
		}
		const tagsCells = Array.from(rows[6].children[1].children);
		expect(tagsCells.some((cell) => cell.classList.contains("before:bg-hairline-strong"))).toBe(false);
		expect(screen.getByTitle("Mon, Oct 19: Green")).toHaveClass("before:bg-hairline-strong");
		expect(screen.getByTitle("Sun, Oct 18: Green")).not.toHaveClass("before:bg-hairline-strong");
		expect(screen.getByTitle("Thu, Oct 15: Green")).not.toHaveClass("before:bg-hairline-strong");
	});

	it("never gives a Monday cell a different width from the others", () => {
		render(<ThrottleStripView days={rangeDays("2026-10-15", 8)} selectedDate={null} onSelectDay={onSelectDay} />);

		const monday = screen.getByTitle("Mon, Oct 19: Green");
		const other = screen.getByTitle("Tue, Oct 20: Green");
		const widths = (cell: HTMLElement) => Array.from(cell.classList).filter((c) => /^(w-|min-w-|flex-|px-|ml-|mr-|pl-|border)/.test(c));
		expect(widths(monday)).toEqual(widths(other));
	});

	it("draws conditions and verdicts from the API's words, with a title on each condition cell", () => {
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={onSelectDay} />);

		expect(screen.getByTitle("Thu, Oct 15: Green")).toHaveClass("bg-good/80", "dark:bg-good");
		expect(screen.getByTitle("Fri, Oct 16: Red; HRV fired")).toHaveClass("bg-bad/80", "dark:bg-bad");
		expect(screen.getByTitle("Sat, Oct 17: Unknown")).toHaveClass("border-hairline-strong");
		expect(screen.getByTitle("Sat, Oct 17: Unknown")).not.toHaveClass("bg-good/80", "bg-bad/80");
		expect(screen.getByTitle("Sun, Oct 18: Red; sleep and readiness fired")).toHaveClass("bg-bad/80", "dark:bg-bad");
		expect(screen.getByTitle("Mon, Oct 19: Green; short sleep fired")).toHaveClass("bg-good/80", "dark:bg-good");
		expect(screen.getByTitle("Thu, Oct 15, HRV: Clear")).toHaveClass("bg-good/80", "dark:bg-good");
		expect(screen.getByTitle("Sun, Oct 18, Sleep: Fired")).toHaveClass("bg-bad/80", "dark:bg-bad");
		expect(screen.getByTitle("Sat, Oct 17, Sleep: No data")).toHaveClass("border-hairline-strong");
		expect(screen.getByTitle("Mon, Oct 19, Short sleep: Fired")).toHaveClass("bg-bad/80", "dark:bg-bad");
	});

	it("makes the condition cells selectable buttons, focusable and activatable by keyboard", async () => {
		const user = userEvent.setup();
		render(<ThrottleStripView days={days} selectedDate="2026-10-16" onSelectDay={onSelectDay} />);

		expect(screen.getByRole("button", { name: "Fri, Oct 16: Red; HRV fired" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("button", { name: "Thu, Oct 15: Green" })).toHaveAttribute("aria-pressed", "false");
		// The cells wear the app's focus-visible style, as the tag chips and the range stepper do.
		expect(screen.getByRole("button", { name: "Thu, Oct 15: Green" })).toHaveClass("outline-none", "focus-visible:outline-2", "focus-visible:outline-brand");

		await user.tab();
		// The roving stop of the row is the selected day's cell.
		expect(screen.getByRole("button", { name: "Fri, Oct 16: Red; HRV fired" })).toHaveFocus();
		await user.keyboard("{Enter}");
		expect(onSelectDay).toHaveBeenCalledWith(null);

		await user.click(screen.getByRole("button", { name: "Thu, Oct 15: Green" }));
		expect(onSelectDay).toHaveBeenCalledWith("2026-10-15");
	});

	// passes-at-base: moveSelection already clamps both ends at Base; the test pins the clamp with a real onSelectDay call so a dropped clamp fails an assertion instead of a throw jsdom swallows
	it("keeps the arrow-key selection clamped at both ends of the strip", async () => {
		const select = vi.fn();
		const user = userEvent.setup();
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={select} />);

		const first = screen.getByRole("button", { name: "Thu, Oct 15: Green" });
		first.focus();
		await user.keyboard("{ArrowLeft}");
		expect(select).toHaveBeenCalledTimes(1);
		expect(select).toHaveBeenCalledWith("2026-10-15");
		expect(first).toHaveFocus();

		select.mockClear();
		const last = screen.getByRole("button", { name: "Mon, Oct 19: Green; short sleep fired" });
		last.focus();
		await user.keyboard("{ArrowRight}");
		expect(select).toHaveBeenCalledTimes(1);
		expect(select).toHaveBeenCalledWith("2026-10-19");
		expect(last).toHaveFocus();
	});

	it("gives the pointer cursor to the clickable condition cells and no other cell", () => {
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={onSelectDay} />);

		const rows = Array.from(screen.getByTestId("strip-grid").children).slice(0, 7);
		// The Condition row's day cells are buttons: they read as clickable on hover.
		for (const cell of Array.from(rows[0].children[1].children)) {
			expect(cell).toHaveClass("cursor-pointer");
		}
		// The four signal rows and the Tags row are spans, not clickable, and must not read as such.
		for (const row of rows.slice(1)) {
			for (const cell of Array.from(row.children[1].children)) {
				expect(cell).not.toHaveClass("cursor-pointer");
			}
		}
	});

	it("labels the Condition cell track as a toolbar for arrow-key navigation", () => {
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={onSelectDay} />);

		const toolbar = screen.getByRole("toolbar", { name: "Days in the strip; arrow keys move" });
		expect(within(toolbar).getByRole("button", { name: "Thu, Oct 15: Green" })).toBeInTheDocument();
	});

	it("marks the selected day with a bar in its slot under the Tags row and draws no ring anywhere", () => {
		// One tagged day, so the ring scan also covers the tagged Tags-row span the old ringOf painted.
		const { unmount } = render(<ThrottleStripView days={days} selectedDate="2026-10-16" onSelectDay={onSelectDay} tags={[{ date: "2026-10-16", tags: ["illness"] }]} />);

		const grid = screen.getByTestId("strip-grid");
		const bar = screen.getByTestId("selection-bar");
		const slots = Array.from(bar.parentElement!.parentElement!.children);
		expect(slots.indexOf(bar.parentElement!)).toBe(1);
		expect(bar).toHaveClass("bg-brand", "h-1");
		for (const element of Array.from(grid.querySelectorAll("*"))) {
			expect(Array.from(element.classList).some((name) => name.startsWith("ring-"))).toBe(false);
		}
		unmount();

		// No selection draws no marker row at all, so the unselected dashboard shots stay byte-identical.
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={onSelectDay} />);
		expect(screen.queryByTestId("selection-bar")).not.toBeInTheDocument();
		// Condition row, five signal rows, Tags row, month axis: nothing between the Tags row and the axis.
		expect(Array.from(screen.getByTestId("strip-grid").children)).toHaveLength(8);
	});

	it("leaves the drawn grid to assistive technology now that its condition cells are focusable buttons", () => {
		render(<ThrottleStripView days={days} selectedDate={null} onSelectDay={onSelectDay} />);

		expect(screen.getByTestId("strip-grid")).not.toHaveAttribute("aria-hidden");
	});

	it("says so when no day has data", () => {
		render(<ThrottleStripView days={[unknownDay, { ...unknownDay, date: "2026-10-18" }]} selectedDate={null} onSelectDay={onSelectDay} />);

		expect(screen.getByText("No wellness data in this range")).toBeInTheDocument();
		expect(screen.queryByRole("table")).not.toBeInTheDocument();
	});

	it("says so for an empty list", () => {
		render(<ThrottleStripView days={[]} selectedDate={null} onSelectDay={onSelectDay} />);

		expect(screen.getByText("No wellness data in this range")).toBeInTheDocument();
	});
});
