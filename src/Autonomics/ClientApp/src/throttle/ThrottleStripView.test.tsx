import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { ThrottleDayDto } from "../api/types";
import { ThrottleStripView } from "./ThrottleStripView";
import { greenDay, redDay, shortSleep, signal, unknownDay } from "./testFixtures";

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

const days = [greenDay, redDay, unknownDay, firedAboveThreshold, shortSleepGreen];

describe("ThrottleStripView", () => {
	it("lists a row per day in order in the screen-reader table", () => {
		render(<ThrottleStripView days={days} />);

		const table = screen.getByRole("table", { name: "Readiness Throttle by day" });
		expect(table).not.toHaveClass("sr-only");
		expect(table.parentElement).toHaveClass("sr-only");
		const rows = within(table).getAllByRole("row");
		expect(rows).toHaveLength(days.length + 1);
		expect(rowText(rows[1])).toEqual(["Thu, Oct 15", "Green", "Clear", "Clear", "Clear", "Clear"]);
		expect(rowText(rows[2])).toEqual(["Fri, Oct 16", "Red", "Fired", "Clear", "Clear", "Clear"]);
		expect(rowText(rows[3])).toEqual(["Sat, Oct 17", "Unknown", "No data", "No data", "No data", "No data"]);
		expect(rowText(rows[4])).toEqual(["Sun, Oct 18", "Red", "Clear", "Fired", "Fired", "Clear"]);
		expect(rowText(rows[5])).toEqual(["Mon, Oct 19", "Green", "Clear", "Clear", "Clear", "Fired"]);
	});

	it("counts the conditions and names the first and last day", () => {
		render(<ThrottleStripView days={days} />);

		expect(screen.getByText("5 days: 2 Green, 2 Red, 1 Unknown")).toBeInTheDocument();
		expect(screen.getByTestId("strip-first")).toHaveTextContent("Thu, Oct 15");
		expect(screen.getByTestId("strip-last")).toHaveTextContent("Mon, Oct 19");
	});

	it("draws conditions and verdicts from the API's words, with a title on each condition cell", () => {
		render(<ThrottleStripView days={days} />);

		expect(screen.getByTitle("Thu, Oct 15: Green")).toHaveClass("bg-good");
		expect(screen.getByTitle("Fri, Oct 16: Red; HRV fired")).toHaveClass("bg-bad");
		expect(screen.getByTitle("Sat, Oct 17: Unknown")).toHaveClass("border-hairline-strong");
		expect(screen.getByTitle("Sat, Oct 17: Unknown")).not.toHaveClass("bg-good", "bg-bad");
		expect(screen.getByTitle("Sun, Oct 18: Red; sleep and readiness fired")).toHaveClass("bg-bad");
		expect(screen.getByTitle("Mon, Oct 19: Green; short sleep fired")).toHaveClass("bg-good");
		expect(screen.getByTitle("Thu, Oct 15, HRV: Clear")).toHaveClass("bg-good");
		expect(screen.getByTitle("Sun, Oct 18, Sleep: Fired")).toHaveClass("bg-bad");
		expect(screen.getByTitle("Sat, Oct 17, Sleep: No data")).toHaveClass("border-hairline-strong");
		expect(screen.getByTitle("Mon, Oct 19, Short sleep: Fired")).toHaveClass("bg-bad");
	});

	it("hides the drawn grid from assistive technology", () => {
		render(<ThrottleStripView days={days} />);

		expect(screen.getByTestId("strip-grid")).toHaveAttribute("aria-hidden", "true");
	});

	it("says so when no day has data", () => {
		render(<ThrottleStripView days={[unknownDay, { ...unknownDay, date: "2026-10-18" }]} />);

		expect(screen.getByText("No wellness data in this range")).toBeInTheDocument();
		expect(screen.queryByRole("table")).not.toBeInTheDocument();
	});

	it("says so for an empty list", () => {
		render(<ThrottleStripView days={[]} />);

		expect(screen.getByText("No wellness data in this range")).toBeInTheDocument();
	});
});
