import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { StrengthAdviceDto } from "../api/types";
import { StrengthRoutineView } from "./StrengthRoutineView";
import { cell, exercise, routine, session } from "./testFixtures";

function matrix() {
	return screen.getByRole("table", { name: "Full Body A exercises" });
}

function row(name: string) {
	return within(matrix()).getByRole("row", { name: new RegExp(`^${name}`) });
}

describe("StrengthRoutineView", () => {
	it("gives the Sessions disclosure its own chevron instead of the native marker", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		const summary = screen.getByText("Sessions (3)").closest("summary") as HTMLElement;
		expect(summary.querySelector('svg[aria-hidden="true"]')).not.toBeNull();
		expect(summary).toHaveClass("list-none");
	});

	it("caps the Exercise column on narrow screens and wraps long names", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ exercises: [exercise("Single Arm Incline Dumbbell Bench Press With Pause", [cell(5001)])] })} />);

		const header = within(matrix()).getByRole("columnheader", { name: "Exercise" });
		const name = within(matrix()).getByRole("rowheader", { name: /^Single Arm/ });
		for (const el of [header, name]) {
			expect(el).toHaveClass("w-40", "min-w-40", "max-w-40", "whitespace-normal", "sm:w-auto", "sm:min-w-0", "sm:max-w-none", "sm:whitespace-nowrap");
			expect(el).not.toHaveClass("whitespace-nowrap");
		}
	});

	it("names the routine with its session count", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		expect(screen.getByRole("heading", { level: 2 })).toHaveTextContent("Full Body A 3 sessions");
	});

	it("lists the sessions with moving time, the timer in the title when it differs, and dashes for what is missing", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ sessions: [session(), session({ activityId: 5002, movingS: null, durationS: 2700, avgHrBpm: null })] })} />);

		const rows = within(screen.getByRole("table", { name: "Full Body A sessions" })).getAllByRole("row");
		const first = within(rows[2]).getAllByRole("cell");
		expect(first.map((c) => c.textContent)).toEqual(["Oct 5", "0h 24m", "18", "164", "5,210.5", "112", "148", "1.4", "61.2"]);
		expect(within(rows[2]).getByText("0h 24m")).toHaveAttribute("title", "Timer 0h 58m");
		const second = within(rows[1]).getAllByRole("cell");
		expect(second[1]).toHaveTextContent("0h 45m");
		expect(within(rows[1]).queryByTitle(/^Timer/)).not.toBeInTheDocument();
		expect(within(second[5]).getByText("—")).toHaveAttribute("title", "No data");
	});

	it("shows the timer duration when the moving time is 0", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ sessions: [session({ activityId: 5002, movingS: 0, durationS: 2700 })] })} />);

		const rows = within(screen.getByRole("table", { name: "Full Body A sessions" })).getAllByRole("row");
		const second = within(rows[1]).getAllByRole("cell");
		expect(second[1]).toHaveTextContent("0h 45m");
		expect(within(rows[1]).queryByTitle(/^Timer/)).toBeNull();
	});

	it("stripes the session rows only above ten sessions", () => {
		const many = (count: number) => Array.from({ length: count }, (_, i) => session({ activityId: 7000 + i, date: "2026-10-05" }));
		const { rerender } = render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ sessions: many(10) })} />);
		expect(within(screen.getByRole("table", { name: "Full Body A sessions" })).getAllByRole("row")[1].className).not.toContain("even:bg-surface-muted");

		rerender(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ sessions: many(11) })} />);
		expect(within(screen.getByRole("table", { name: "Full Body A sessions" })).getAllByRole("row")[1].className).toContain("even:bg-surface-muted");
	});

	it("pins the Exercise header like its row cells and leaves the Δ kg column and the dates scrolling", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		const headers = within(matrix()).getAllByRole("columnheader");
		for (const pinned of [headers[0], within(row("Overhead Press")).getByRole("rowheader")]) {
			expect(pinned).toHaveClass("sticky", "left-0", "bg-surface");
		}
		expect(headers[1]).not.toHaveClass("sticky");
		expect(within(row("Overhead Press")).getAllByRole("cell")[0]).not.toHaveClass("sticky");
	});

	it("keeps two sessions of one day as two columns, told apart", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		const headers = within(matrix())
			.getAllByRole("columnheader")
			.map((h) => h.textContent);
		expect(headers).toEqual(["Exercise", "Δ kg", "Advice", "10-12 #2", "10-12 #1", "10-05"]);
	});

	it("shows the newest session first and the weights beside their own date", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		const sessions = within(screen.getByRole("table", { name: "Full Body A sessions" })).getAllByRole("row");
		expect(within(sessions[1]).getAllByRole("cell")[0]).toHaveTextContent("Oct 12");
		expect(within(sessions[3]).getAllByRole("cell")[0]).toHaveTextContent("Oct 5");
		const headers = within(matrix()).getAllByRole("columnheader");
		expect(headers[1]).toHaveTextContent("Δ kg");
		expect(headers[3]).toHaveTextContent("10-12 #2");
		expect(within(row("Overhead Press")).getAllByRole("cell")[2]).toHaveTextContent("27.0 ×10");
	});

	it("keeps the ascending numbering of two sessions on one day, the later one on the left", () => {
		const two = routine({
			sessions: [session({ activityId: 1, date: "2026-10-12" }), session({ activityId: 2, date: "2026-10-12" })],
			exercises: [exercise("Goblet Squat", [cell(1, { maxWeightKg: 10 }), cell(2, { maxWeightKg: 20 })])],
		});
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={two} />);

		expect(
			within(matrix())
				.getAllByRole("columnheader")
				.map((h) => h.textContent),
		).toEqual(["Exercise", "Δ kg", "Advice", "10-12 #2", "10-12 #1"]);
		expect(
			within(row("Goblet Squat"))
				.getAllByRole("cell")
				.map((c) => c.textContent),
		).toEqual(["+4.7 kg", "—", "20.0 ×10", "10.0 ×10"]);
	});

	it("does not mutate the routine it renders", () => {
		const input = routine();
		const { rerender } = render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={input} />);
		rerender(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={input} />);

		expect(input.sessions.map((s) => s.activityId)).toEqual([5001, 5002, 5003]);
		expect(within(screen.getByRole("table", { name: "Full Body A sessions" })).getAllByRole("row")[1]).toHaveTextContent("Oct 12");
	});

	it("shows a weight, bodyweight and not performed apart", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		const squat = within(row("Goblet Squat")).getAllByRole("cell");
		expect(squat.map((c) => c.textContent)).toEqual(["+4.7 kg", "—", "44.7 ×10", "42.5 ×10", "40.0 ×10"]);
		expect(squat[4]).toHaveAttribute("title", "3 sets · 30 reps · Volume 480.0 kg");
		const pullUp = within(row("Pull Up")).getAllByRole("cell");
		expect(pullUp[4]).toHaveTextContent("BW ×10");
		expect(within(pullUp[4]).getByText("BW ×10")).toHaveAttribute("title", "Bodyweight");
		expect(within(pullUp[2]).getByText("—")).toHaveAttribute("title", "Not performed");
	});

	it("averages the reps over the sets, and shows the weight alone without both counts", () => {
		const cells = [cell(5001, { maxWeightKg: 42.5, sets: 3, reps: 32 }), cell(5002, { maxWeightKg: 42.5, sets: null, reps: null, volumeKg: null }), cell(5003, { maxWeightKg: null, sets: 2, reps: 16 })];
		render(
			<StrengthRoutineView
				onOpenActivity={vi.fn()}
				index={0}
				routine={routine({ exercises: [exercise("Row", cells), exercise("Zero", [cell(5001, { sets: 0, reps: 0 }), cell(5002, { sets: 3, reps: null }), cell(5003, { sets: null, reps: 9 })])] })}
			/>,
		);

		const rowCells = within(row("Row")).getAllByRole("cell");
		expect(rowCells.map((c) => c.textContent)).toEqual(["+4.7 kg", "—", "BW ×8", "42.5", "42.5 ×11"]);
		expect(rowCells[4]).toHaveAttribute("title", "3 sets · 32 reps · Volume 480.0 kg");
		expect(rowCells[3]).not.toHaveAttribute("title");
		expect(
			within(row("Zero"))
				.getAllByRole("cell")
				.map((c) => c.textContent),
		).toEqual(["+4.7 kg", "—", "40.0", "40.0", "40.0"]);
		expect(screen.getByText("kg × reps per set (average over the sets)")).toBeInTheDocument();
	});

	it("shows the weight alone when the watch logged sets without reps, and keeps the counts in the title", () => {
		const cells = [cell(5001, { maxWeightKg: 40, sets: 3, reps: 30 }), cell(5002, { maxWeightKg: null, sets: 2, reps: 0, volumeKg: null }), cell(5003, { maxWeightKg: 26, sets: 1, reps: 0, volumeKg: null })];
		const press = routine({ exercises: [exercise("Cable Core Press", cells)] });
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={press} />);

		const rowCells = within(row("Cable Core Press")).getAllByRole("cell");
		expect(rowCells.map((c) => c.textContent)).toEqual(["+4.7 kg", "—", "26.0", "BW", "40.0 ×10"]);
		expect(rowCells[2]).toHaveAttribute("title", "1 set · 0 reps");
		expect(rowCells[3]).toHaveAttribute("title", "2 sets · 0 reps");
		expect(within(rowCells[3]).getByText("BW")).toHaveAttribute("title", "Bodyweight");
	});

	it("leads with the matrix and keeps the sessions in a closed disclosure", () => {
		const { container } = render(<StrengthRoutineView onOpenActivity={vi.fn()} index={2} routine={routine()} />);

		const details = container.querySelector("details")!;
		const summary = screen.getByText("Sessions (3)");
		expect(summary.tagName).toBe("SUMMARY");
		expect(summary).toHaveClass("min-h-11", "focus-visible:outline-brand");
		expect(details).not.toHaveAttribute("open");
		expect(details).toContainElement(screen.getByRole("table", { name: "Full Body A sessions" }));
		expect(matrix().compareDocumentPosition(details) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
		expect(container.querySelector("section")).toHaveAttribute("id", "routine-2");
		expect(container.querySelector("section")).toHaveClass("scroll-mt-20");
	});

	it("opens the sessions when the summary is clicked", async () => {
		const { container } = render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		await userEvent.click(screen.getByText("Sessions (3)"));

		expect(container.querySelector("details")).toHaveAttribute("open");
	});

	it("flags the outlier the API flagged, even when the weight looks close", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		const press = within(row("Overhead Press"));
		expect(press.getAllByTitle("Flagged outlier (excluded from delta)")).toHaveLength(1);
		expect(press.getByText("Flagged outlier")).toBeInTheDocument();
		expect(within(row("Goblet Squat")).queryByText("Flagged outlier")).not.toBeInTheDocument();
	});

	it("colours the delta by its sign as shown and explains a missing one", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		const delta = (name: string) => within(row(name)).getAllByRole("cell")[0];
		expect(delta("Goblet Squat").firstElementChild).toHaveClass("text-good");
		expect(delta("Goblet Squat").firstElementChild).toHaveAttribute("title", "40.0 kg → 44.7 kg");
		expect(delta("Overhead Press").firstElementChild).toHaveClass("text-bad");
		expect(delta("Overhead Press")).toHaveTextContent("-2.0 kg");
		expect(delta("Farmer Carry").firstElementChild).toHaveClass("text-muted");
		expect(delta("Farmer Carry")).toHaveTextContent("0.0 kg");
		expect(within(delta("Pull Up")).getByText("—")).toHaveAttribute("title", "Fewer than 2 non-outlier weighted sessions");
	});

	it("tones a delta that rounds to zero as zero", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ exercises: [exercise("Tiny", [cell(5001)], { deltaKg: 0.04 }), exercise("Tinier", [cell(5001)], { deltaKg: -0.04 })] })} />);

		for (const name of ["Tiny", "Tinier"]) {
			const delta = within(row(name)).getAllByRole("cell")[0];
			expect(delta).toHaveTextContent("0.0 kg");
			expect(delta.firstElementChild).toHaveClass("text-muted");
		}
	});

	it("says so when the routine has no tracked exercise", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ exercises: [] })} />);

		expect(screen.getByText("No tracked strength exercises in this routine")).toBeInTheDocument();
		expect(screen.queryByRole("table", { name: "Full Body A exercises" })).not.toBeInTheDocument();
	});
});

describe("StrengthRoutineView activity entry", () => {
	it("opens the activity detail from the matrix header and the session date buttons", async () => {
		const onOpenActivity = vi.fn();
		render(
			<StrengthRoutineView
				onOpenActivity={onOpenActivity}
				index={0}
				routine={routine({ sessions: [session({ activityId: 5001, date: "2026-10-01" }), session({ activityId: 5002, date: "2026-10-02" }), session({ activityId: 5003, date: "2026-10-03" })] })}
			/>,
		);

		// The matrix header is named by its visible label (10-01), the session table by its visible date (Oct 1).
		const matrixHeader = within(matrix()).getByRole("button", { name: "10-01" });
		const dateButton = screen.getByRole("button", { name: "Details for Oct 1" });
		// Class only: jsdom has no layout. The 44 px mobile target and the always-visible underline are proven by make visual.
		for (const button of [matrixHeader, dateButton]) {
			expect(button).toHaveClass("h-11", "underline");
		}

		const user = userEvent.setup();
		await user.click(matrixHeader);
		await user.click(dateButton);
		expect(onOpenActivity).toHaveBeenNthCalledWith(1, 5001);
		expect(onOpenActivity).toHaveBeenNthCalledWith(2, 5001);
	});

	it("names two same-day matrix headers distinctly", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ sessions: [session({ activityId: 5001, date: "2026-10-01" }), session({ activityId: 5002, date: "2026-10-01" })] })} />);

		const first = within(matrix()).getByRole("button", { name: "10-01 #1" });
		const second = within(matrix()).getByRole("button", { name: "10-01 #2" });
		expect(first).toHaveTextContent("10-01 #1");
		expect(second).toHaveTextContent("10-01 #2");
	});

	it("names the matrix column header by its visible label, with the hint as a description", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		const header = within(matrix()).getByRole("button", { name: "10-05" });
		expect(header).toHaveAccessibleName("10-05");
		expect(header).toHaveAccessibleDescription("open details");
	});

	it("shows the add-load verdict with the working sets it read, the suggestion and the RIR reminder", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ exercises: [exercise("Goblet Squat", [cell(5001)], { advice: advice() })] })} />);

		const adviceCell = within(row("Goblet Squat")).getByRole("cell", { name: /Add load/ });
		expect(adviceCell).toHaveTextContent("Read 2 working sets: 12 × 100.0 kg, 12 × 100.0 kg on 10-12 · 1 warm-up set ignored · Suggested 102.5 kg · the ≤1 RIR check is yours");
	});

	it("shows hold without the suggestion or the RIR reminder", () => {
		const hold = advice({
			verdict: "hold",
			suggestedWeightKg: null,
			warmupSetsIgnored: 0,
			workingSets: [
				{ reps: 10, weightKg: 100 },
				{ reps: 12, weightKg: 100 },
			],
		});
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ exercises: [exercise("Goblet Squat", [cell(5001)], { advice: hold })] })} />);

		const adviceCell = within(row("Goblet Squat")).getByRole("cell", { name: /Hold/ });
		expect(adviceCell).toHaveTextContent("Read 2 working sets: 10 × 100.0 kg, 12 × 100.0 kg on 10-12");
		expect(adviceCell).not.toHaveTextContent("Suggested");
		expect(adviceCell).not.toHaveTextContent("RIR");
	});

	it("offers the bodyweight copy instead of a suggestion on a too-light verdict", () => {
		const tooLight = advice({ verdict: "tooLight", incrementKg: null, suggestedWeightKg: null, warmupSetsIgnored: 0, workingSets: [{ reps: 14, weightKg: null }] });
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine({ exercises: [exercise("Pull Up", [cell(5001)], { advice: tooLight })] })} />);

		const adviceCell = within(row("Pull Up")).getByRole("cell", { name: /Too light/ });
		expect(adviceCell).toHaveTextContent("Read 1 working set: 14 reps BW on 10-12 · add reps or a harder variation · the ≤1 RIR check is yours");
	});

	it("dashes the advice of an exercise no rep range is configured for", () => {
		render(<StrengthRoutineView onOpenActivity={vi.fn()} index={0} routine={routine()} />);

		expect(within(matrix()).getByRole("columnheader", { name: "Advice" })).toBeInTheDocument();
		expect(within(row("Goblet Squat")).getByRole("cell", { name: "—" })).toBeInTheDocument();
	});
});

function advice(overrides: Partial<StrengthAdviceDto> = {}): StrengthAdviceDto {
	return {
		verdict: "addLoad",
		minReps: 8,
		maxReps: 12,
		incrementKg: 2.5,
		suggestedWeightKg: 102.5,
		sessionActivityId: 5003,
		sessionDate: "2026-10-12",
		workingSets: [
			{ reps: 12, weightKg: 100 },
			{ reps: 12, weightKg: 100 },
		],
		warmupSetsIgnored: 1,
		...overrides,
	};
}
