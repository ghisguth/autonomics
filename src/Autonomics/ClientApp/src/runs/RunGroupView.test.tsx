import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { RunComparisonSessionDto, RunComparisonVerdict, WorkoutType } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { RunGroupView } from "./RunGroupView";
import { deltas, group, session, sessions } from "./testFixtures";

const metric = (name: string) => screen.getByRole("group", { name });
const rows = () => within(screen.getByRole("table")).getAllByRole("row").slice(1);
const cellsOf = (row: HTMLElement) => within(row).getAllByRole("cell");

describe("RunGroupView heading and basis", () => {
	it.each<[WorkoutType, string]>([
		["threshold", "Threshold"],
		["intervals", "Intervals"],
		["vo2max", "VO2 max"],
		["sprint", "Sprint"],
		["longZ2", "Long run Z2"],
		["baseRecovery", "Base / recovery"],
		["trail", "Trail"],
		["treadmill", "Treadmill"],
		["other", "Other"],
	])("labels %s as %s with its session count", (workoutType, label) => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ workoutType })} />);

		expect(screen.getByRole("heading", { level: 2 })).toHaveTextContent(`${label} 4 sessions`);
	});

	it("counts a single session in the singular", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session()], deltas: null })} />);

		expect(screen.getByRole("heading", { level: 2 })).toHaveTextContent("1 session");
	});

	it("names the route of a routed long Z2 group in its heading and its section id", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ workoutType: "longZ2", route: "River bend" })} />);

		expect(screen.getByRole("heading", { level: 2 })).toHaveTextContent("Long run Z2 — River bend");
		expect(document.getElementById("runs-longZ2-river-bend-0")).not.toBeNull();
		expect(document.getElementById("runs-longZ2")).toBeNull();
	});

	it("says a peak group is judged on the peak and the averages are context, behind the info popover", async () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "peak" })} />);
		const sentence = "Judged on the peak: fastest 1 km at max HR. Session-average pace and HR are context only (easy running pads them).";

		const info = screen.getByRole("button", { name: "How this type is judged" });
		expect(info).toHaveAttribute("aria-expanded", "false");
		expect(screen.getByText(sentence)).not.toBeVisible();
		await userEvent.click(info);

		expect(info).toHaveAttribute("aria-expanded", "true");
		expect(screen.getByText(sentence)).toBeVisible();
		expect(info).toHaveAttribute("aria-controls", screen.getByText(sentence).id);

		await userEvent.click(info);
		expect(info).toHaveAttribute("aria-expanded", "false");
		expect(screen.getByText(sentence)).not.toBeVisible();
	});

	it("says a steady-state group is judged on steady-state pace, HR and respiration", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "steadyState" })} />);

		expect(screen.getByText("Judged on steady-state pace, HR and respiration.")).not.toBeVisible();
	});

	it("names the rule once in the header when every session matched it", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, workoutRule: "4 x 1 km" }), session({ activityId: 2, workoutRule: "4 x 1 km" })], deltas: null })} />);

		expect(screen.getByRole("heading", { level: 2 })).toHaveTextContent("2 sessions · rule 4 x 1 km");
		for (const row of rows()) {
			expect(cellsOf(row)[0]).not.toHaveTextContent("4 x 1 km");
		}
	});

	it("says no rule matched in the header when no session matched one", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1 }), session({ activityId: 2 })], deltas: null })} />);

		expect(screen.getByRole("heading", { level: 2 })).toHaveTextContent("2 sessions · no rule matched");
	});

	it("closes the judging panel on Escape and gives the focus back to its button", async () => {
		render(
			<>
				<button type="button">elsewhere</button>
				<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "steadyState" })} />
			</>,
		);
		const info = screen.getByRole("button", { name: "How this type is judged" });
		await userEvent.click(info);
		screen.getByRole("button", { name: "elsewhere" }).focus();
		expect(info).not.toHaveFocus();

		await userEvent.keyboard("{Escape}");

		expect(info).toHaveAttribute("aria-expanded", "false");
		expect(info).toHaveFocus();
	});

	it("listens for Escape only while the panel is open", async () => {
		render(
			<>
				<button type="button">elsewhere</button>
				<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "steadyState" })} />
			</>,
		);
		const elsewhere = screen.getByRole("button", { name: "elsewhere" });
		elsewhere.focus();

		await userEvent.keyboard("{Escape}");

		expect(elsewhere).toHaveFocus();
	});

	// passes-at-base: locks the existing effect cleanup; the falsifier's red proof deletes only that cleanup return and this case fails
	it("stops listening for Escape once the panel was opened and closed again", async () => {
		render(
			<>
				<button type="button">elsewhere</button>
				<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "steadyState" })} />
			</>,
		);
		const info = screen.getByRole("button", { name: "How this type is judged" });
		await userEvent.click(info);
		await userEvent.click(info);
		expect(info).toHaveAttribute("aria-expanded", "false");
		const elsewhere = screen.getByRole("button", { name: "elsewhere" });
		elsewhere.focus();

		await userEvent.keyboard("{Escape}");

		expect(elsewhere).toHaveFocus();
	});

	it("closes the judging panel on a pointer down outside it and keeps it open on one inside", async () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "steadyState" })} />);
		const info = screen.getByRole("button", { name: "How this type is judged" });
		const panel = screen.getByText("Judged on steady-state pace, HR and respiration.");
		await userEvent.click(info);

		await userEvent.pointer({ keys: "[MouseLeft>]", target: panel });
		expect(info).toHaveAttribute("aria-expanded", "true");

		await userEvent.pointer({ keys: "[MouseLeft>]", target: screen.getByRole("heading", { level: 2 }) });
		expect(info).toHaveAttribute("aria-expanded", "false");
	});

	it("sits below the sticky header", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "peak" })} />);

		expect(screen.getByText(/^Judged on the peak/)).toHaveClass("z-30");
	});

	it("gives the section a stable id for the strip", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ workoutType: "longZ2" })} />);

		expect(screen.getByRole("heading", { level: 2 }).closest("section")).toHaveAttribute("id", "runs-longZ2");
	});
});

describe("RunGroupView verdict", () => {
	it.each<[RunComparisonVerdict, string, string]>([
		["improving", "Improving", "text-good"],
		["regressing", "Regressing", "text-bad"],
		["mixed", "Mixed signal", "text-caution"],
		["easierAtSlowerPace", "Easier at a slower pace", "text-secondary"],
		["insufficientData", "Not enough data", "text-muted"],
	])("shows %s as %s in %s", (verdict, text, tone) => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ verdict })} />);

		const badge = screen.getByText(text);
		expect(badge).toHaveClass(tone);
		expect(badge.querySelector("svg")).not.toBeNull();
	});

	it("prints the judged deltas once, not the API's summary as well", () => {
		const summary = "fastest 1 km -6.9 s, max HR -3.0 bpm (first 2 vs last 2 of 4)";
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ verdictSummary: summary })} />);

		expect(screen.queryByText(summary)).toBeNull();
		expect(screen.getAllByText(/first 2 vs last 2 of 4/)).toHaveLength(1);
		expect(metric("Fastest 1 km")).toHaveTextContent("-6.9 s");
	});

	it("says there is nothing to compare below six sessions", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session()], deltas: null, verdict: "insufficientData", verdictSummary: null })} />);

		expect(screen.getByText("Fewer than 6 sessions: nothing to compare yet")).toBeInTheDocument();
		expect(screen.queryByText(/first \d+ vs last/)).not.toBeInTheDocument();
		expect(rows()).toHaveLength(1);
	});

	it.each([
		["peak" as const, "No peak data in a comparison window"],
		["steadyState" as const, "No pace data in a comparison window"],
	])("explains a missing summary on a %s group with six or more sessions", (basis, text) => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis, sessions: sessions(6), deltas: null, verdict: "insufficientData", verdictSummary: null })} />);

		expect(screen.getByText(text)).toBeInTheDocument();
	});

	it("shows neither window nor deltas nor disclosure without deltas", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ deltas: null, verdict: "insufficientData", verdictSummary: null })} />);

		expect(screen.queryByText(/More deltas/)).not.toBeInTheDocument();
		expect(screen.queryByRole("group", { name: "Fastest 1 km" })).not.toBeInTheDocument();
		expect(screen.queryByText(/first \d+ vs last/)).not.toBeInTheDocument();
	});

	it("still shows the deltas when the verdict is insufficient data", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ verdict: "insufficientData", verdictSummary: null })} />);

		expect(screen.getByText("Not enough data")).toBeInTheDocument();
		expect(metric("Fastest 1 km")).toHaveTextContent("-6.9 s");
	});
});

describe("RunGroupView verdict header deltas", () => {
	it("names the windows and their dates", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group()} />);

		expect(screen.getByText("first 2 vs last 2 of 4")).toBeInTheDocument();
		expect(screen.getByText("Sep 5–12 → Oct 17–24")).toBeInTheDocument();
	});
	it("counts the eligible sessions in the deltas caption when a session is flagged", () => {
		render(
			<RunGroupView
				onOpenActivity={vi.fn()}
				group={group({ sessions: [session({ activityId: 1001, z2ComplianceFlag: "planned Z2, avg HR 138 bpm (limit 130)" }), session({ activityId: 1002 }), session({ activityId: 1003 }), session({ activityId: 1004 })] })}
			/>,
		);

		expect(screen.getByText("first 2 vs last 2 of 3")).toBeInTheDocument();
	});

	it.each([
		["peak" as const, ["Fastest 1 km", "Max HR"], ["Fastest 5 km", "Avg pace", "Avg HR", "Respiration", "Avg power", "W/bpm", "Z4 time", "Load"], "More deltas (8)"],
		["steadyState" as const, ["Avg pace", "Avg HR", "Respiration"], ["Fastest 1 km", "Fastest 5 km", "Max HR", "Avg power", "W/bpm", "Z4 time", "Load"], "More deltas (7)"],
	])("shows the judging deltas of a %s group inline and the rest inside the disclosure", async (basis, judged, rest, summary) => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis })} />);

		const disclosure = screen.getByText(summary, { selector: "summary" }).closest("details") as HTMLElement;
		expect(disclosure).not.toHaveAttribute("open");
		for (const name of judged) {
			expect(metric(name).closest("details")).toBeNull();
			expect(metric(name).querySelector(".font-semibold")).not.toBeNull();
		}

		for (const name of rest) {
			expect(metric(name).closest("details")).toBe(disclosure);
		}

		await userEvent.click(screen.getByText(summary));
		for (const name of rest) {
			expect(metric(name)).toBeVisible();
		}
	});

	it("shows each delta signed with its unit", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group()} />);

		expect(metric("Fastest 1 km")).toHaveTextContent("-6.9 s");
		expect(metric("Fastest 5 km")).toHaveTextContent("-21.4 s");
		expect(metric("Avg pace")).toHaveTextContent("-3.2 s/km");
		expect(metric("Avg HR")).toHaveTextContent("+2.0 bpm");
		expect(metric("Max HR")).toHaveTextContent("-3.0 bpm");
		expect(metric("Respiration")).toHaveTextContent("-0.5 brpm");
		expect(metric("Avg power")).toHaveTextContent("+4.0 W");
		expect(metric("W/bpm")).toHaveTextContent("+0.02");
		expect(metric("Z4 time")).toHaveTextContent("+1.5 min");
		expect(metric("Load")).toHaveTextContent("+6.2");
	});

	it("colours the peak metrics by direction and leaves the context metrics neutral", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "peak", deltas: deltas({ fastest1kS: -6.9, fastest5kS: 5, maxHrBpm: 3, avgHrBpm: 2, avgPaceSPerKm: -3.2, avgPowerW: 4, trainingLoad: 6.2, z4Min: 1.5 }) })} />);

		expect(within(metric("Fastest 1 km")).getByText("-6.9 s")).toHaveClass("text-good");
		expect(within(metric("Fastest 5 km")).getByText("+5.0 s")).toHaveClass("text-bad");
		expect(within(metric("Max HR")).getByText("+3.0 bpm")).toHaveClass("text-bad");
		for (const [name, text] of [
			["Avg HR", "+2.0 bpm"],
			["Avg pace", "-3.2 s/km"],
			["Avg power", "+4.0 W"],
			["Z4 time", "+1.5 min"],
			["Load", "+6.2"],
		]) {
			expect(within(metric(name)).getByText(text)).toHaveClass("text-secondary");
		}
	});

	it("colours the steady-state metrics by direction and leaves the peak metrics neutral", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "steadyState", deltas: deltas({ avgHrBpm: 2, avgPaceSPerKm: -3.2, avgRespiration: -0.5, avgPowerW: 4, wPerBpm: -0.02, fastest1kS: -6.9, maxHrBpm: -3 }) })} />);

		expect(within(metric("Avg HR")).getByText("+2.0 bpm")).toHaveClass("text-bad");
		expect(within(metric("Avg pace")).getByText("-3.2 s/km")).toHaveClass("text-good");
		expect(within(metric("Respiration")).getByText("-0.5 brpm")).toHaveClass("text-good");
		expect(within(metric("Avg power")).getByText("+4.0 W")).toHaveClass("text-good");
		expect(within(metric("W/bpm")).getByText("-0.02")).toHaveClass("text-bad");
		expect(within(metric("Fastest 1 km")).getByText("-6.9 s")).toHaveClass("text-secondary");
		expect(within(metric("Max HR")).getByText("-3.0 bpm")).toHaveClass("text-secondary");
	});

	it("shows a change that rounds to zero as 0.0, uncoloured", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "peak", deltas: deltas({ maxHrBpm: -0.04, fastest1kS: 0 }) })} />);

		const maxHr = within(metric("Max HR")).getByText("0.0 bpm");
		expect(maxHr).toHaveClass("text-secondary");
		expect(maxHr).not.toHaveClass("text-good");
		expect(within(metric("Fastest 1 km")).getByText("0.0 s")).toHaveClass("text-secondary");
	});

	it("shows a metric without a value in a window as a dash with a reason", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ deltas: deltas({ avgPowerW: null }) })} />);

		expect(within(metric("Avg power")).getByTitle("No value in a window")).toHaveTextContent("—");
	});
});

describe("RunGroupView session table", () => {
	it("lists the newest session first without mutating the group", () => {
		const input = group({ sessions: [session({ activityId: 1, date: "2026-10-01" }), session({ activityId: 2, date: "2026-10-08" })], deltas: null });
		const { rerender } = render(<RunGroupView onOpenActivity={vi.fn()} group={input} />);
		rerender(<RunGroupView onOpenActivity={vi.fn()} group={input} />);

		expect(rows().map((row) => cellsOf(row)[0].textContent)).toEqual(["Oct 8", "Oct 1"]);
		expect(input.sessions.map((s) => s.activityId)).toEqual([1, 2]);
	});

	it("shows a session in its columns with units and formats", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ date: "2026-10-03", workoutRule: "4 x 1 km" })], deltas: null })} />);

		const [first] = rows();
		expect(cellsOf(first).map((cell) => cell.textContent)).toEqual(["Oct 3", "8.04 km", "40:15", "5:00/km", "4:32", "23:22", "152.3", "181.0", "12.4", "31.2", "262.0", "1.72", "3.4%", "94.5"]);
	});

	it("rounds a clock to whole seconds before splitting", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ durationS: 59.6, fastest1kS: 271.6 })], deltas: null })} />);

		const cells = cellsOf(rows()[0]);
		expect(cells[2]).toHaveTextContent("1:00");
		expect(cells[4]).toHaveTextContent("4:32");
	});

	it("shows a missing z4Min as a dash with a reason and a real zero as 0.0", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, z4Min: null }), session({ activityId: 2, z4Min: 0 })], deltas: null })} />);

		const [zero, missing] = rows();
		expect(within(cellsOf(missing)[8]).getByTitle("Not recorded")).toHaveTextContent("—");
		expect(cellsOf(zero)[8]).toHaveTextContent("0.0");
		expect(cellsOf(zero)[8]).not.toHaveTextContent("—");
	});

	it("marks an optical or unknown heart-rate source and not a strap", () => {
		render(
			<RunGroupView
				onOpenActivity={vi.fn()}
				group={group({ sessions: [session({ activityId: 1, hrSource: "strap" }), session({ activityId: 2, hrSource: "optical" }), session({ activityId: 3, hrSource: "unknown" })], deltas: null })}
			/>,
		);

		const [unknown, optical, strap] = rows();
		expect(within(strap).queryByText(/HR/)).not.toBeInTheDocument();
		expect(within(optical).getByText("optical HR")).toHaveClass("text-caution");
		expect(within(unknown).getByText("HR source unknown")).toHaveClass("text-caution");
	});

	// passes-at-base: an unflagged unknown source already renders "HR source unknown"; M4.69 keeps the backend from flagging it.
	it("keeps an unflagged unknown heart-rate source as HR source unknown, never as a missing strap", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, hrSource: "unknown" })], deltas: null })} />);

		const [only] = rows();
		expect(within(only).getByText("HR source unknown")).toBeInTheDocument();
		expect(within(only).queryByText("No strap on a hard run")).not.toBeInTheDocument();
	});

	it("warns prominently when a hard session has no strap heart rate", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, hrSource: "optical", hrSourceFlagged: true }), session({ activityId: 2, hrSource: "optical" })], deltas: null })} />);

		const [unflagged, flagged] = rows();
		expect(within(flagged).getByText("No strap on a hard run")).toHaveClass("font-semibold");
		expect(within(unflagged).queryByText("No strap on a hard run")).not.toBeInTheDocument();
	});

	it("shows the cadence-lock minutes of a session that lost some", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, cadenceLockExcludedMin: 2.5 }), session({ activityId: 2 })], deltas: null })} />);

		const [plain, locked] = rows();
		expect(within(locked).getByText("2.5 min cadence lock")).toBeInTheDocument();
		expect(within(plain).queryByText(/cadence lock/)).not.toBeInTheDocument();
	});

	it("shows a planned-Z2 compliance flag prominently under the session date", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, z2ComplianceFlag: "planned Z2, avg HR 138 bpm (limit 130)" }), session({ activityId: 2 })], deltas: null })} />);

		const [plain, flagged] = rows();
		expect(within(plain).queryByText(/planned Z2/)).not.toBeInTheDocument();
		const flag = within(flagged).getByText("planned Z2, avg HR 138 bpm (limit 130)");
		expect(flag).toHaveClass("text-caution", "font-semibold");
		expect(flag.closest("td")).toBe(cellsOf(flagged)[0]);
	});

	it("notes the excluded runs when a group has flagged ones", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, z2ComplianceFlag: "planned Z2, Z4 12.5 min (limit 5)" }), session({ activityId: 2 })], deltas: null })} />);

		expect(screen.getByText((content, element) => element?.tagName === "P" && content === "1 planned-Z2 run over the Z2 ceilings is flagged below and left out of the deltas and verdict.")).toBeInTheDocument();
	});

	it("explains a long-run group short of six compliant sessions", () => {
		render(
			<RunGroupView
				onOpenActivity={vi.fn()}
				group={group({
					workoutType: "longZ2",
					basis: "steadyState",
					sessions: sessions(8).map((s, i) => (i < 3 ? session({ ...s, z2ComplianceFlag: "planned Z2, avg HR 138 bpm (limit 130)" }) : s)),
					deltas: null,
					verdict: "insufficientData",
					verdictSummary: null,
				})}
			/>,
		);

		expect(screen.getByText("Only 5 of 8 sessions are compliant planned Z2; fewer than 6 to compare yet")).toBeInTheDocument();
	});

	it("hides the pace columns and the pace deltas of a heart-rate group", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ workoutType: "treadmill", basis: "heartRate" })} />);

		expect(screen.getByRole("table", { name: "Treadmill sessions" })).toBeInTheDocument();
		expect(screen.queryByRole("columnheader", { name: "Avg pace" })).not.toBeInTheDocument();
		expect(screen.queryByRole("columnheader", { name: "Fast 1 km" })).not.toBeInTheDocument();
		expect(screen.queryByRole("columnheader", { name: "Fast 5 km" })).not.toBeInTheDocument();
		expect(screen.queryByRole("group", { name: "Fastest 1 km" })).not.toBeInTheDocument();
		expect(screen.queryByRole("group", { name: "Fastest 5 km" })).not.toBeInTheDocument();
		expect(screen.queryByRole("group", { name: "Avg pace" })).not.toBeInTheDocument();
		expect(screen.getByRole("group", { name: "Avg HR" })).toBeInTheDocument();
	});

	it("renders two sessions on one date as two rows without a duplicate-key warning", () => {
		const errors = vi.spyOn(console, "error").mockImplementation(() => undefined);
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, date: "2026-10-03", distanceKm: 5 }), session({ activityId: 2, date: "2026-10-03", distanceKm: 9 })], deltas: null })} />);

		const [a, b] = rows();
		expect(cellsOf(a)[1]).toHaveTextContent("9.00 km");
		expect(cellsOf(b)[1]).toHaveTextContent("5.00 km");
		expect(errors).not.toHaveBeenCalled();
		errors.mockRestore();
	});

	it("emphasises the judging columns and mutes the context columns of a peak group", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "peak" })} />);

		expect(screen.getByRole("columnheader", { name: "Fast 1 km" })).toHaveClass("text-primary", "font-semibold");
		expect(screen.getByRole("columnheader", { name: "Max HR" })).toHaveClass("text-primary", "font-semibold");
		expect(screen.getByRole("columnheader", { name: "Fast 5 km" })).not.toHaveClass("text-primary");
		const pace = screen.getByRole("columnheader", { name: "Avg pace" });
		expect(pace).toHaveClass("text-muted");
		expect(pace).toHaveAttribute("title");
		expect(screen.getByRole("columnheader", { name: "Avg HR" })).toHaveClass("text-muted");
	});

	it("emphasises pace, heart rate and respiration on a steady-state group, not power or W/bpm", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "steadyState" })} />);

		for (const name of ["Avg pace", "Avg HR", "Resp"]) {
			expect(screen.getByRole("columnheader", { name })).toHaveClass("text-primary", "font-semibold");
		}

		for (const name of ["Avg power", "W/bpm", "Fast 1 km"]) {
			const header = screen.getByRole("columnheader", { name });
			expect(header).not.toHaveClass("text-primary");
			expect(header).not.toHaveClass("font-semibold");
		}
	});

	it("emphasises the cells of the judging columns only", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ basis: "steadyState", sessions: [session()], deltas: null })} />);

		const cells = cellsOf(rows()[0]);
		const emphasised = cells.filter((cell) => cell.className.includes("text-primary font-medium")).map((cell) => cell.textContent);
		expect(emphasised).toEqual(["5:00/km", "152.3", "31.2"]);
	});

	it("shows each session's rule under its date when the group mixes rules", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, workoutRule: "4 x 1 km" }), session({ activityId: 2 })], deltas: null })} />);

		const heading = screen.getByRole("heading", { level: 2 });
		expect(heading).not.toHaveTextContent("· rule");
		expect(heading).not.toHaveTextContent("no rule matched");
		const [newest, older] = rows();
		expect(cellsOf(older)[0]).toHaveTextContent("4 x 1 km");
		expect(within(cellsOf(older)[0]).getByTitle("4 x 1 km")).toHaveTextContent("4 x 1 km");
		expect(cellsOf(newest)[0]).toHaveTextContent("No rule matched");
	});

	it("keeps the date column sticky on an opaque row", () => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ workoutRule: "4 x 1 km" }), session({ activityId: 2 })], deltas: null })} />);

		expect(screen.getByRole("columnheader", { name: "Date" })).toHaveClass("sticky", "left-0");
		for (const row of rows()) {
			expect(row).toHaveClass("bg-surface");
			expect(cellsOf(row)[0]).toHaveClass("sticky", "left-0", "bg-inherit");
		}
	});

	it.each([
		[10, false],
		[11, true],
	])("stripes only above ten sessions: %s sessions, striped %s", (count, striped) => {
		render(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: sessions(count), deltas: null })} />);

		expect(rows()).toHaveLength(count);
		expect(rows().filter((row) => row.className.includes("even:bg-surface-muted"))).toHaveLength(striped ? count : 0);
	});
});

describe("RunGroupView Z4 hint", () => {
	it("points to Settings when the group has heart rate but zero Z4 minutes", () => {
		renderWithProviders(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: [session({ activityId: 1, z4Min: null }), session({ activityId: 2, z4Min: null, hrSource: "optical" })], deltas: null })} />);

		const link = screen.getByRole("link", { name: "Settings" });
		expect(link).toHaveAttribute("href", "/settings");
		expect(link.closest("p")).toHaveTextContent("No Z4 minutes: zone time needs an HR zone profile for these dates. Add one in Settings, then reprocess the activities.");
	});

	// passes-at-base: pins that the hint stays away from groups with Z4 data or without FIT heart rate
	it.each<[string, RunComparisonSessionDto[]]>([
		["a session has Z4 minutes", [session({ activityId: 1, z4Min: null }), session({ activityId: 2, z4Min: 0 })]],
		["no run has FIT heart rate", [session({ activityId: 1, hrSource: "unknown", z4Min: null }), session({ activityId: 2, hrSource: "unknown", z4Min: null })]],
	])("says nothing about zones when %s", (_reason, fixture) => {
		renderWithProviders(<RunGroupView onOpenActivity={vi.fn()} group={group({ sessions: fixture, deltas: null })} />);

		expect(screen.queryByRole("link", { name: "Settings" })).toBeNull();
	});
});

describe("RunGroupView activity entry", () => {
	it("opens the activity detail of a session from its date button", async () => {
		const onOpenActivity = vi.fn();
		render(<RunGroupView onOpenActivity={onOpenActivity} group={group({ sessions: [session({ activityId: 42, date: "2026-10-01" })], deltas: null })} />);

		const button = screen.getByRole("button", { name: "Details for Oct 1" });
		expect(button).toHaveTextContent("Oct 1");
		// Class only: jsdom has no layout. The 44 px mobile target and the always-visible underline are proven by make visual.
		expect(button).toHaveClass("h-11", "underline");
		await userEvent.click(button);
		expect(onOpenActivity).toHaveBeenCalledWith(42);
	});
});
