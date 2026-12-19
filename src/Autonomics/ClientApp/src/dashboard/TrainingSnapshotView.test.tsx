import { render, screen, within } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { describe, expect, it } from "vitest";
import type { DailyWellnessDto, RunComparisonsResponse, StrengthResponse, WellnessResponse } from "../api/types";
import { group as runGroup, session as runSession } from "../runs/testFixtures";
import { routine, session as strengthSession } from "../strength/testFixtures";
import { emptyDay, vo2Trend } from "../wellness/testFixtures";
import { TrainingSnapshotView, type Remote } from "./TrainingSnapshotView";

const range = { from: "2026-11-10", to: "2026-11-12" };

const full: DailyWellnessDto = {
	...emptyDay("2026-11-12"),
	vo2Max: 51.4,
	loadAerobicLow: 190,
	loadAerobicHigh: 90,
	loadAnaerobic: 30,
	loadAerobicLowTargetMin: 140,
	loadAerobicLowTargetMax: 280,
	loadAerobicHighTargetMin: 100,
	loadAerobicHighTargetMax: 220,
	loadAnaerobicTargetMin: null,
	loadAnaerobicTargetMax: null,
	loadBalanceFeedback: "AEROBIC_HIGH_SHORTAGE",
	acuteLoad: 343,
	chronicLoad: 385,
	acwr: 0.891,
	acwrStatus: "OPTIMAL",
	acuteLoadOptimalMin: 250,
	acuteLoadOptimalMax: 450,
};

function wellnessOf(days: DailyWellnessDto[], withTrend = true): Remote<WellnessResponse> {
	return { state: "ready", data: { from: "2026-08-14", to: "2026-11-12", metrics: [], days, vo2Trend: withTrend ? vo2Trend : null } };
}

const runs: Remote<RunComparisonsResponse> = {
	state: "ready",
	data: {
		from: "2026-08-14",
		to: "2026-11-12",
		totalRuns: 3,
		groups: [runGroup({ sessions: [runSession({ activityId: 1, date: "2026-11-08", distanceKm: 5 }), runSession({ activityId: 2, date: "2026-11-12", distanceKm: 8.4, workoutRule: "Threshold" })] })],
	},
};
const strength: Remote<StrengthResponse> = {
	state: "ready",
	data: {
		from: "2026-08-14",
		to: "2026-11-12",
		sessions: 2,
		spanDays: 10,
		sessionsPerWeek: 1,
		plannedSessionsPerWeek: 0,
		plannedSessions: 0,
		compliancePercent: null,
		totalTonnageKg: 1,
		setsPerWeek: 1,
		workMinutesPerWeek: 1,
		routines: [routine({ routine: "Full Body A", sessions: [strengthSession({ activityId: 5, date: "2026-11-09", sets: 12 }), strengthSession({ activityId: 6, date: "2026-11-12", sets: 18 })] })],
	},
};

function view(props: { wellness?: Remote<WellnessResponse>; runs?: Remote<RunComparisonsResponse>; strength?: Remote<StrengthResponse>; today?: string; search?: string } = {}) {
	return render(
		<MemoryRouter>
			<TrainingSnapshotView range={range} today={props.today ?? "2026-11-12"} search={props.search ?? ""} wellness={props.wellness ?? wellnessOf([full])} runs={props.runs ?? runs} strength={props.strength ?? strength} />
		</MemoryRouter>,
	);
}

const tile = (name: string) => screen.getByRole("heading", { level: 3, name }).parentElement as HTMLElement;

describe("TrainingSnapshotView", () => {
	it("is one section of four tiles, in a grid that is one column then two with no xl column class", () => {
		view();

		const section = screen.getByRole("heading", { level: 2, name: "Training snapshot" }).closest("section") as HTMLElement;
		expect(
			within(section)
				.getAllByRole("heading", { level: 3 })
				.map((heading) => heading.textContent),
		).toEqual(["VO2 max", "Load focus", "Acute:chronic", "Last 7 days"]);
		const grid = screen.getByTestId("snapshot-grid").className.split(" ");
		expect(grid).toEqual(expect.arrayContaining(["grid-cols-1", "sm:grid-cols-2"]));
		expect(grid.some((token) => token.startsWith("xl:grid-cols-"))).toBe(false);
		expect(tile("Last 7 days").className).not.toContain("sm:col-span-2");
		for (const name of ["VO2 max", "Load focus", "Acute:chronic", "Last 7 days"]) {
			expect(tile(name).querySelector(".flex-1")).not.toBeNull();
		}
	});

	it("shows the steps section inside Last 7 days for the seven complete days before today and links to the steps trend", () => {
		const stepsDays = [
			{ ...full, date: "2026-11-05", steps: 9000, stepGoal: 9000 },
			{ ...full, date: "2026-11-06", steps: 8000, stepGoal: 10000 },
			{ ...full, date: "2026-11-07", steps: 9500, stepGoal: null },
			{ ...full, date: "2026-11-08", steps: null, stepGoal: 10000 },
			{ ...full, date: "2026-11-09", steps: 12000, stepGoal: 11000 },
			{ ...full, date: "2026-11-10", steps: 9500, stepGoal: 9000 },
			{ ...full, date: "2026-11-11", steps: 5000, stepGoal: 9000 },
			{ ...full, date: "2026-11-12", steps: 100, stepGoal: 9000 },
		];
		view({ wellness: wellnessOf(stepsDays), search: "?range=30d" });

		const week = tile("Last 7 days");
		const steps = within(week).getByText("Steps · Nov 5–11").parentElement as HTMLElement;
		expect(within(steps).getByText("3 / 5 days met")).toBeInTheDocument();
		const cells = within(steps).getAllByRole("img");
		for (const cell of cells) {
			expect(cell).toHaveClass("h-3");
		}
		expect(cells.map((cell) => cell.className).map((className) => (className.includes("bg-good") ? "met" : className.includes("bg-bad") ? "missed" : "unjudged"))).toEqual([
			"met",
			"missed",
			"unjudged",
			"unjudged",
			"met",
			"met",
			"missed",
		]);
		expect(cells.map((cell) => cell.getAttribute("aria-label"))).toEqual([
			"Thu, Nov 5: 9,000 steps of 9,000 goal",
			"Fri, Nov 6: 8,000 steps of 10,000 goal",
			"Sat, Nov 7: 9,500 steps, no goal",
			"Sun, Nov 8: no steps of 10,000 goal",
			"Mon, Nov 9: 12,000 steps of 11,000 goal",
			"Tue, Nov 10: 9,500 steps of 9,000 goal",
			"Wed, Nov 11: 5,000 steps of 9,000 goal",
		]);
		expect(within(steps).getByText("5,000 / 9,000 steps")).toBeInTheDocument();
		const link = within(week).getByRole("link", { name: "Steps trend" });
		expect(link).toHaveAttribute("href", "/wellness?range=30d&family=activity");
	});

	it("never counts today as missed while its steps are still counting", () => {
		// The range ends today and today is far below its goal: a seventh judged day would read 1 / 2 with today missed.
		const stepsDays = [
			{ ...full, date: "2026-11-06", steps: 9500, stepGoal: 9000 },
			{ ...full, date: "2026-11-12", steps: 100, stepGoal: 9000 },
		];
		view({ wellness: wellnessOf(stepsDays) });

		const steps = within(tile("Last 7 days")).getByText("Steps · Nov 5–11").parentElement as HTMLElement;
		expect(within(steps).getByText("1 / 1 day met")).toBeInTheDocument();
		expect(within(steps).queryByText(/Nov 12/)).not.toBeInTheDocument();
		expect(
			within(steps)
				.getAllByRole("img")
				.some((cell) => (cell.getAttribute("aria-label") ?? "").includes("Nov 12")),
		).toBe(false);
	});

	it("says so inside Last 7 days when the last seven days carry no step goals", () => {
		view({ wellness: wellnessOf([{ ...full, date: "2026-11-11", steps: 9500, stepGoal: null }]) });

		expect(within(tile("Last 7 days")).getByText("No step goals in the last 7 days")).toBeInTheDocument();
	});

	it("shows the latest VO2 max, as of its day when that is not the range end, with the phase chip and the trend link", () => {
		view({ wellness: wellnessOf([{ ...full, date: "2026-11-10" }]), search: "?range=30d" });

		const vo2 = tile("VO2 max");
		expect(within(vo2).getByText("51.4")).toBeInTheDocument();
		expect(within(vo2).getByText("ml/kg/min")).toBeInTheDocument();
		expect(within(vo2).getByText("as of Tue, Nov 10")).toBeInTheDocument();
		expect(within(vo2).getByText("Decline")).toBeInTheDocument();
		const trendLink = within(vo2).getByRole("link", { name: "VO2 max trend" });
		expect(trendLink).toHaveAttribute("href", "/wellness?range=30d&family=vo2");
		expect(trendLink).toHaveClass("text-muted");
		expect(trendLink).not.toHaveClass("text-brand");
		expect(trendLink.querySelector("svg")).not.toBeNull();
		expect(vo2.querySelector("svg path[data-line]")).not.toBeNull();
		expect(vo2.querySelector("svg")).toHaveClass("h-14");
	});

	it("does not say as of when the latest value is on the range end", () => {
		view({ today: "2026-11-18" });

		expect(within(tile("VO2 max")).queryByText(/as of/)).not.toBeInTheDocument();
	});

	it("shows the load focus with three bars in Garmin's order, each in its category colour", () => {
		view({ search: "?range=30d" });

		const focus = tile("Load focus");
		expect(within(focus).getByText("High aerobic shortage")).toBeInTheDocument();
		const bars = within(focus).getAllByRole("img");
		expect(bars.map((bar) => bar.getAttribute("aria-label"))).toEqual(["Anaerobic 30, no target", "High aerobic 90, target 100 to 220", "Low aerobic 190, target 140 to 280"]);
		expect(bars.map((bar) => bar.querySelector("[data-fill]")?.className)).toEqual([expect.stringContaining("bg-chart-4"), expect.stringContaining("bg-chart-3"), expect.stringContaining("bg-chart-2")]);
		expect(bars.map((bar) => bar.querySelector("[data-target]") !== null)).toEqual([false, true, true]);
		expect(within(focus).getByRole("link", { name: "Load balance" })).toHaveAttribute("href", "/wellness?range=30d&family=load");
	});

	it("shows the acute and chronic load, the ACWR with Garmin's status chip, and the acute load sparkline", () => {
		view({ search: "?range=30d" });

		const acute = tile("Acute:chronic");
		expect(within(acute).getByText("343 / 385")).toBeInTheDocument();
		expect(within(acute).getByText("ACWR 0.89")).toBeInTheDocument();
		expect(within(acute).getByText("Optimal").className).toContain("bg-good-subtle");
		expect(acute.querySelector("path[data-range]")).not.toBeNull();
		expect(acute.querySelector("svg")).toHaveClass("h-14");
		expect(within(acute).getByRole("link", { name: "Acute load" })).toHaveAttribute("href", "/wellness?range=30d&family=load");
	});

	it("colours a high ACWR by Garmin's status, not by the number", () => {
		view({ wellness: wellnessOf([{ ...full, acwrStatus: "HIGH", acwr: 0.5 }]) });

		expect(within(tile("Acute:chronic")).getByText("High").className).toContain("bg-caution-subtle");
	});

	it("counts the last 7 days and lists the activities of the range end under Today", () => {
		view({ search: "?range=30d" });

		const week = tile("Last 7 days");
		expect(within(week).getByText("Nov 6–12")).toBeInTheDocument();
		expect(within(week).getByText("2 runs · 13.4 km")).toBeInTheDocument();
		expect(within(week).getByText("2 sessions · 30 sets")).toBeInTheDocument();
		expect(within(week).getByText("Today")).toBeInTheDocument();
		expect(
			within(week)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Threshold · 8.4 km", "Full Body A · 18 sets"]);
		expect(within(week).getByRole("link", { name: "All runs" })).toHaveAttribute("href", "/runs?range=30d");
		expect(within(week).getByRole("link", { name: "All strength" })).toHaveAttribute("href", "/strength?range=30d");
	});

	it("names the day instead of Today when the range does not end today, includes the range end in the steps window, and counts 0 sessions when no strength was logged", () => {
		view({
			today: "2026-11-18",
			wellness: wellnessOf([{ ...full, date: "2026-11-12", steps: 10000, stepGoal: 9000 }]),
			strength: { state: "ready", data: { ...(strength.state === "ready" ? strength.data : ({} as StrengthResponse)), routines: [] } },
		});

		const week = tile("Last 7 days");
		expect(within(week).getByText("Thu, Nov 12")).toBeInTheDocument();
		expect(within(week).queryByText("Today")).not.toBeInTheDocument();
		expect(within(week).getByText("Steps · Nov 6–12")).toBeInTheDocument();
		expect(within(week).getByText("0 sessions")).toBeInTheDocument();
		expect(
			within(week)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Threshold · 8.4 km"]);
	});

	it("shows a dash with its reason when no session has sets", () => {
		const data = strength.state === "ready" ? strength.data : ({} as StrengthResponse);
		view({ strength: { state: "ready", data: { ...data, routines: [routine({ sessions: [strengthSession({ date: "2026-11-12", sets: null })] })] } } });

		const week = tile("Last 7 days");
		expect(within(week).getByTitle("No sets recorded")).toHaveTextContent("—");
		expect(
			within(week)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Threshold · 8.4 km", "Full Body A"]);
	});

	it("says Nothing logged on the range end when the last 7 days have activities only on earlier days", () => {
		const runData = runs.state === "ready" ? runs.data : ({} as RunComparisonsResponse);
		const strengthData = strength.state === "ready" ? strength.data : ({} as StrengthResponse);
		view({
			runs: { state: "ready", data: { ...runData, groups: [runGroup({ sessions: [runSession({ activityId: 1, date: "2026-11-08", distanceKm: 5 })] })] } },
			strength: { state: "ready", data: { ...strengthData, routines: [routine({ sessions: [strengthSession({ activityId: 5, date: "2026-11-09", sets: 12 })] })] } },
		});

		const week = tile("Last 7 days");
		expect(within(week).getByText("1 run · 5.0 km")).toBeInTheDocument();
		expect(within(week).getByText("1 session · 12 sets")).toBeInTheDocument();
		expect(within(week).getByText("Nothing logged")).toBeInTheDocument();
	});

	it("shows each empty state beside the filled tile it replaces", () => {
		view({
			wellness: wellnessOf([emptyDay("2026-11-12")]),
			runs: { state: "ready", data: { from: "", to: "", totalRuns: 0, groups: [] } },
			strength: { state: "ready", data: { ...(strength.state === "ready" ? strength.data : ({} as StrengthResponse)), routines: [] } },
		});

		expect(within(tile("VO2 max")).getByText("No VO2 max in the last 90 days")).toBeInTheDocument();
		expect(within(tile("Load focus")).getByText("No load balance in the last 90 days")).toBeInTheDocument();
		expect(within(tile("Acute:chronic")).getByText("No acute load in the last 90 days")).toBeInTheDocument();
		expect(within(tile("Last 7 days")).getByText("No runs or strength in the last 7 days")).toBeInTheDocument();
		expect(within(tile("Last 7 days")).getByText("No step goals in the last 7 days")).toBeInTheDocument();
		expect(screen.queryByText("343 / 385")).not.toBeInTheDocument();
	});

	it("says it is loading, one line per tile", () => {
		view({ wellness: { state: "pending" }, runs: { state: "pending" }, strength: { state: "pending" } });

		expect(within(tile("VO2 max")).getAllByText("Loading…")).toHaveLength(1);
		expect(within(tile("Load focus")).getAllByText("Loading…")).toHaveLength(1);
		expect(within(tile("Acute:chronic")).getAllByText("Loading…")).toHaveLength(1);
		expect(within(tile("Last 7 days")).getAllByText("Loading…")).toHaveLength(1);
	});

	it("shows loading in the steps section while runs and strength keep standing when only wellness is pending", () => {
		view({ wellness: { state: "pending" } });

		const week = tile("Last 7 days");
		expect(within(week).getAllByText("Loading…")).toHaveLength(1);
		expect(within(week).getByText("2 runs · 13.4 km")).toBeInTheDocument();
		expect(within(week).getByText("2 sessions · 30 sets")).toBeInTheDocument();
	});

	it("shows a wellness error in its three tiles and the steps section of Last 7 days, as alerts", () => {
		view({ wellness: { state: "error", message: "Server down" } });

		expect(within(tile("VO2 max")).getByRole("alert")).toHaveTextContent("Server down");
		expect(within(tile("Load focus")).getByRole("alert")).toHaveTextContent("Server down");
		expect(within(tile("Acute:chronic")).getByRole("alert")).toHaveTextContent("Server down");
		expect(within(tile("Last 7 days")).getByRole("alert")).toHaveTextContent("Server down");
		expect(within(tile("Last 7 days")).getByText("2 runs · 13.4 km")).toBeInTheDocument();
	});

	it("keeps the strength half standing when the runs read fails", () => {
		view({ runs: { state: "error", message: "Runs failed" } });

		const week = tile("Last 7 days");
		expect(within(week).getByRole("alert")).toHaveTextContent("Runs failed");
		expect(within(week).getByText("2 sessions · 30 sets")).toBeInTheDocument();
		expect(
			within(week)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Full Body A · 18 sets"]);
	});

	it("puts each load focus row on one line inside a container wrapper and shows the optimal range legend", () => {
		const { rerender } = view();

		const focus = tile("Load focus");
		const bars = within(focus).getAllByRole("img");
		expect(bars).toHaveLength(3);
		const wrapper = bars[0].parentElement as HTMLElement;
		expect(wrapper).toHaveClass("@container");
		for (const bar of bars) {
			expect(bar.parentElement).toBe(wrapper);
			expect(bar).toHaveClass("flex", "items-center", "@max-[18rem]:flex-col", "@max-[18rem]:items-stretch");
			expect(bar).not.toHaveClass("flex-col");
			expect(bar.children).toHaveLength(3);
			const [label, track, value] = Array.from(bar.children) as [HTMLElement, HTMLElement, HTMLElement];
			expect(label.tagName).toBe("SPAN");
			expect(label).toHaveClass("w-24", "shrink-0", "text-secondary");
			expect(track).toHaveAttribute("data-track");
			expect(track).toHaveClass("h-3", "min-w-0", "flex-1", "@max-[18rem]:flex-none");
			expect(value).toHaveClass("w-10", "shrink-0", "tabular-nums", "text-right");
		}
		expect(within(focus).getByText("Optimal range")).toBeInTheDocument();

		const noTargets: DailyWellnessDto = {
			...full,
			loadAerobicLowTargetMin: null,
			loadAerobicLowTargetMax: null,
			loadAerobicHighTargetMin: null,
			loadAerobicHighTargetMax: null,
			loadAnaerobicTargetMin: null,
			loadAnaerobicTargetMax: null,
		};
		rerender(
			<MemoryRouter>
				<TrainingSnapshotView range={range} today="2026-11-12" search="" wellness={wellnessOf([noTargets])} runs={runs} strength={strength} />
			</MemoryRouter>,
		);
		expect(within(tile("Load focus")).queryByText("Optimal range")).not.toBeInTheDocument();
	});
});
