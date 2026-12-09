import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StrengthRoutineView } from "./StrengthRoutineView";
import { cell, exercise, routine, session } from "./testFixtures";

function matrix() {
	return screen.getByRole("table", { name: "Full Body A exercises" });
}

function row(name: string) {
	return within(matrix()).getByRole("row", { name: new RegExp(`^${name}`) });
}

describe("StrengthRoutineView", () => {
	it("names the routine with its session count", () => {
		render(<StrengthRoutineView routine={routine()} />);

		expect(screen.getByRole("heading", { level: 2 })).toHaveTextContent("Full Body A 3 sessions");
	});

	it("lists the sessions with moving time, the timer in the title when it differs, and dashes for what is missing", () => {
		render(<StrengthRoutineView routine={routine({ sessions: [session(), session({ activityId: 5002, movingS: null, durationS: 2700, avgHrBpm: null })] })} />);

		const rows = within(screen.getByRole("table", { name: "Full Body A sessions" })).getAllByRole("row");
		const first = within(rows[1]).getAllByRole("cell");
		expect(first.map((c) => c.textContent)).toEqual(["Oct 5", "0h 24m", "18", "164", "5,210.5", "112", "148", "1.4", "61.2"]);
		expect(within(rows[1]).getByText("0h 24m")).toHaveAttribute("title", "Timer 0h 58m");
		const second = within(rows[2]).getAllByRole("cell");
		expect(second[1]).toHaveTextContent("0h 45m");
		expect(within(rows[2]).queryByTitle(/^Timer/)).not.toBeInTheDocument();
		expect(within(second[5]).getByText("—")).toHaveAttribute("title", "No data");
	});

	it("stripes the session rows only above ten sessions", () => {
		const many = (count: number) => Array.from({ length: count }, (_, i) => session({ activityId: 7000 + i, date: "2026-10-05" }));
		const { rerender } = render(<StrengthRoutineView routine={routine({ sessions: many(10) })} />);
		expect(screen.getAllByRole("row")[1].className).not.toContain("even:bg-surface-muted");

		rerender(<StrengthRoutineView routine={routine({ sessions: many(11) })} />);
		expect(screen.getAllByRole("row")[1].className).toContain("even:bg-surface-muted");
	});

	it("keeps two sessions of one day as two columns, told apart", () => {
		render(<StrengthRoutineView routine={routine()} />);

		const headers = within(matrix())
			.getAllByRole("columnheader")
			.map((h) => h.textContent);
		expect(headers).toEqual(["Exercise", "10-05", "10-12 #1", "10-12 #2", "Δ kg"]);
	});

	it("shows a weight, bodyweight and not performed apart", () => {
		render(<StrengthRoutineView routine={routine()} />);

		const squat = within(row("Goblet Squat")).getAllByRole("cell");
		expect(squat.map((c) => c.textContent)).toEqual(["40.0", "42.5", "44.7", "+4.7 kg"]);
		expect(squat[0]).toHaveAttribute("title", "Volume 480.0 kg");
		const pullUp = within(row("Pull Up")).getAllByRole("cell");
		expect(pullUp[0]).toHaveTextContent("BW");
		expect(within(pullUp[0]).getByText("BW")).toHaveAttribute("title", "Bodyweight");
		expect(within(pullUp[2]).getByText("—")).toHaveAttribute("title", "Not performed");
	});

	it("flags the outlier the API flagged, even when the weight looks close", () => {
		render(<StrengthRoutineView routine={routine()} />);

		const press = within(row("Overhead Press"));
		expect(press.getAllByTitle("Flagged outlier (excluded from delta)")).toHaveLength(1);
		expect(press.getByText("Flagged outlier")).toBeInTheDocument();
		expect(within(row("Goblet Squat")).queryByText("Flagged outlier")).not.toBeInTheDocument();
	});

	it("colours the delta by its sign as shown and explains a missing one", () => {
		render(<StrengthRoutineView routine={routine()} />);

		const delta = (name: string) => within(row(name)).getAllByRole("cell").at(-1)!;
		expect(delta("Goblet Squat").firstElementChild).toHaveClass("text-good");
		expect(delta("Goblet Squat").firstElementChild).toHaveAttribute("title", "40.0 kg → 44.7 kg");
		expect(delta("Overhead Press").firstElementChild).toHaveClass("text-bad");
		expect(delta("Overhead Press")).toHaveTextContent("-2.0 kg");
		expect(delta("Farmer Carry").firstElementChild).toHaveClass("text-muted");
		expect(delta("Farmer Carry")).toHaveTextContent("0.0 kg");
		expect(within(delta("Pull Up")).getByText("—")).toHaveAttribute("title", "Fewer than 2 non-outlier weighted sessions");
	});

	it("tones a delta that rounds to zero as zero", () => {
		render(<StrengthRoutineView routine={routine({ exercises: [exercise("Tiny", [cell(5001)], { deltaKg: 0.04 }), exercise("Tinier", [cell(5001)], { deltaKg: -0.04 })] })} />);

		for (const name of ["Tiny", "Tinier"]) {
			const delta = within(row(name)).getAllByRole("cell").at(-1)!;
			expect(delta).toHaveTextContent("0.0 kg");
			expect(delta.firstElementChild).toHaveClass("text-muted");
		}
	});

	it("says so when the routine has no tracked exercise", () => {
		render(<StrengthRoutineView routine={routine({ exercises: [] })} />);

		expect(screen.getByText("No tracked strength exercises in this routine")).toBeInTheDocument();
		expect(screen.queryByRole("table", { name: "Full Body A exercises" })).not.toBeInTheDocument();
	});
});
