import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { DailyWellnessDto, DayTagsDto } from "../api/types";
import { addDays } from "../dateRange/range";
import { formatLocalDay } from "../format/time";
import { emptyDay, wellnessResponse } from "./testFixtures";
import { WellnessView } from "./WellnessView";
import { wellnessFamilies } from "./wellnessFamilies";

function renderView(family: string, withTrend = true) {
	return render(<WellnessView family={family} onFamilyChange={() => undefined} data={wellnessResponse([], withTrend)} />);
}

function renderWith(family: string, days: DailyWellnessDto[], extra: { shortSleepHours?: number | null; dayTags?: readonly DayTagsDto[]; today?: string } = {}) {
	const base = wellnessResponse([]);
	return render(<WellnessView family={family} onFamilyChange={() => undefined} data={{ ...base, days }} shortSleepHours={extra.shortSleepHours} dayTags={extra.dayTags} today={extra.today} />);
}

/** Whether the grid cell of a chart spans both columns. */
function span(title: string): boolean {
	return screen.getByRole("heading", { level: 3, name: title }).closest("figure")?.parentElement?.classList.contains("lg:col-span-2") ?? false;
}

describe("WellnessView", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	it("marks the family tab and shows its charts and its table", () => {
		renderView("sleep");

		expect(screen.getByRole("button", { name: "Sleep" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("button", { name: "Vitals" })).toHaveAttribute("aria-pressed", "false");
		expect(screen.getByRole("heading", { level: 3, name: "Sleep duration" })).toBeInTheDocument();
		expect(screen.getByRole("heading", { level: 3, name: "Sleep stages" })).toBeInTheDocument();
		expect(screen.queryByRole("heading", { level: 3, name: "VO2 max" })).not.toBeInTheDocument();
		const table = screen.getByRole("table", { name: "Daily wellness" });
		expect(within(table).getByText("7h 30m")).toBeInTheDocument();
		expect(within(table).getByText("7h 00m")).toBeInTheDocument();
		expect(within(screen.getByRole("table", { name: "Sleep duration" })).getByText("7.5")).toBeInTheDocument();
	});

	it("lists the newest day first", () => {
		renderView("sleep");

		const rows = within(screen.getByRole("table", { name: "Daily wellness" })).getAllByRole("row");
		expect(rows[1]).toHaveTextContent("Nov 12");
	});

	it("reports the chosen tab", async () => {
		const onFamilyChange = vi.fn();
		render(<WellnessView family="vo2" onFamilyChange={onFamilyChange} data={wellnessResponse([])} />);

		await userEvent.setup().click(screen.getByRole("button", { name: "Load balance" }));

		expect(onFamilyChange).toHaveBeenCalledWith("load");
	});

	it("shows a null cell as a dash with a title and a real zero as a zero", () => {
		renderView("sleep");

		const row = within(screen.getByRole("table", { name: "Daily wellness" })).getByRole("row", { name: /Nov 12/ });
		expect(within(row).getAllByText("—")[0]).toHaveAttribute("title", "No data in this range");
		expect(within(row).getByText("0")).toBeInTheDocument();
	});

	it("names the hidden days on the checkbox and shows them again when it is cleared", async () => {
		renderView("sleep");
		const table = screen.getByRole("table", { name: "Daily wellness" });
		const box = screen.getByRole("checkbox", { name: "Hide 1 day without data" });

		expect(box).toBeChecked();
		expect(within(table).queryByText("Wed, Nov 11")).not.toBeInTheDocument();

		await userEvent.setup().click(box);

		expect(box).not.toBeChecked();
		expect(within(table).getByText("Wed, Nov 11")).toBeInTheDocument();
	});

	it("counts several hidden days in the plural", () => {
		const data = wellnessResponse([]);
		render(<WellnessView family="sleep" onFamilyChange={() => undefined} data={{ ...data, days: [...data.days, emptyDay("2026-11-13"), emptyDay("2026-11-14")] }} />);

		expect(screen.getByRole("checkbox", { name: "Hide 3 days without data" })).toBeChecked();
	});

	it("shows no checkbox when every day has data", () => {
		const data = wellnessResponse([]);
		render(<WellnessView family="sleep" onFamilyChange={() => undefined} data={{ ...data, days: data.days.filter((day) => day.date !== "2026-11-11") }} />);

		expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
		expect(within(screen.getByRole("table", { name: "Daily wellness" })).getByText("Thu, Nov 12")).toBeInTheDocument();
	});

	it("decodes the training status and the fitness trend", () => {
		renderView("vo2");

		const table = screen.getByRole("table", { name: "Daily wellness" });
		expect(within(table).getByText("Tapering")).toBeInTheDocument();
		expect(within(table).getByText("Improving")).toBeInTheDocument();
	});

	it("shows training status, fitness trend and HRV status as toned chips", () => {
		const { unmount } = renderView("vo2");
		const table = screen.getByRole("table", { name: "Daily wellness" });
		expect(within(table).getByText("Tapering")).toHaveClass("rounded-full", "text-muted");
		expect(within(table).getByText("Improving")).toHaveClass("rounded-full", "text-good");
		unmount();

		renderView("recovery");

		const chip = within(screen.getByRole("table", { name: "Daily wellness" })).getByText("Balanced");
		expect(chip).toHaveClass("rounded-full", "bg-good-subtle", "text-good");
		expect(screen.queryByText("BALANCED")).not.toBeInTheDocument();
	});

	it("draws the VO2 chart with its phases and lists them with the real dates and a signed change", () => {
		renderView("vo2");

		expect(screen.getByRole("heading", { level: 3, name: "VO2 max" })).toBeInTheDocument();
		const bands = screen.getByRole("list", { name: "VO2 max bands" });
		expect(
			within(bands)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Improvement: Nov 10–11", "Decline: Nov 12"]);
		const phases = screen.getByRole("table", { name: "VO2 phases" });
		const rows = within(phases).getAllByRole("row");
		expect(rows).toHaveLength(3);
		expect(within(rows[2]).getByText("Improvement")).toBeInTheDocument();
		expect(within(rows[2]).getByText("Tue, Oct 20")).toBeInTheDocument();
		expect(within(rows[2]).getByText("+1.0")).toBeInTheDocument();
		expect(within(rows[1]).getByText("Decline")).toBeInTheDocument();
		expect(within(rows[1]).getByText("-0.4")).toBeInTheDocument();
		expect(within(rows[2]).getByText("—")).toHaveAttribute("title", "No data in this range");
	});

	it("draws the measured VO2 days as points and the rolling mean as a line", () => {
		const { container } = renderView("vo2");

		const width = (name: string) => Number(container.querySelector(`.recharts-line-curve[name="${name}"]`)?.getAttribute("stroke-width"));
		expect(width("Measured")).toBe(0);
		expect(width("Rolling mean")).toBe(2);
		expect(container.querySelector(".recharts-bar")).toBeNull();
	});

	it("says there is no data when the API sent no VO2 trend", () => {
		renderView("vo2", false);

		expect(screen.getByText("No data in this range", { selector: "p" })).toBeInTheDocument();
		expect(screen.queryByRole("table", { name: "VO2 phases" })).not.toBeInTheDocument();
	});

	it("lays the charts out in two columns from the large breakpoint, the odd last one across both", () => {
		const { container } = renderView("sleep");

		expect(container.querySelector(".grid.gap-4.lg\\:grid-cols-2")).not.toBeNull();
		expect(span("Sleep duration")).toBe(false);
		expect(span("Sleep score")).toBe(false);
		expect(span("Sleep stages")).toBe(true);
	});

	it("spans the wide HRV chart and leaves an even rest of charts in pairs", () => {
		const days = [{ ...emptyDay("2026-11-10"), hrvLastNightMs: 50, restingHrBpm: 50, readinessScore: 70 }];
		renderWith("recovery", days);

		expect(span("Heart rate variability")).toBe(true);
		expect(span("Resting heart rate")).toBe(false);
		expect(span("Readiness")).toBe(false);
	});

	it("spans the last of an odd rest of charts after the wide one", () => {
		const days = [{ ...emptyDay("2026-11-10"), hrvLastNightMs: 50, restingHrBpm: 50, readinessScore: 70, bodyBatteryCharged: 80 }];
		renderWith("recovery", days);

		expect(span("Heart rate variability")).toBe(true);
		expect(span("Resting heart rate")).toBe(false);
		expect(span("Readiness")).toBe(false);
		expect(span("Body battery")).toBe(true);
	});

	it("leaves the VO2 max chart outside the grid at full width", () => {
		const { container } = renderView("vo2");

		const vo2 = screen.getByRole("heading", { level: 3, name: "VO2 max" }).closest("figure");
		expect(vo2?.parentElement?.classList.contains("grid")).toBe(false);
		expect(container.querySelector(".grid")?.contains(vo2 ?? null)).toBe(false);
	});

	it("leaves out a chart without any value in the range and names it in one muted line", () => {
		const days = [{ ...emptyDay("2026-11-10"), maxHrBpm: 150, stressAvg: 30 }];
		renderWith("vitals", days);

		expect(screen.queryByRole("heading", { level: 3, name: "Blood pressure" })).not.toBeInTheDocument();
		expect(screen.getByRole("heading", { level: 3, name: "Maximum heart rate" })).toBeInTheDocument();
		expect(screen.getByRole("heading", { level: 3, name: "Stress" })).toBeInTheDocument();
		expect(screen.getByText("No data in this range: Blood pressure, Blood oxygen, Respiration")).toHaveClass("text-sm", "text-muted");
	});

	it("draws every chart as before when no chart of the family has data", () => {
		renderWith("vitals", [emptyDay("2026-11-10")]);

		expect(screen.getAllByRole("heading", { level: 3 }).map((heading) => heading.textContent)).toEqual(["Blood pressure", "Maximum heart rate", "Blood oxygen", "Respiration", "Stress"]);
		expect(screen.queryByText(/^No data in this range: /)).not.toBeInTheDocument();
	});

	it("drops the Hydration series when every value is zero, and the Fluids chart when Sweat loss is empty too", () => {
		const zero = [
			{ ...emptyDay("2026-11-10"), hydrationMl: 0, sweatLossMl: 400 },
			{ ...emptyDay("2026-11-11"), hydrationMl: null, sweatLossMl: 300 },
		];
		const { unmount } = renderWith("activity", zero);

		expect(
			within(screen.getByRole("table", { name: "Fluids" }))
				.getAllByRole("columnheader")
				.map((c) => c.textContent),
		).toEqual(["Date", "Sweat loss (ml)"]);
		unmount();

		const used = [
			{ ...emptyDay("2026-11-10"), hydrationMl: 0, sweatLossMl: 400 },
			{ ...emptyDay("2026-11-11"), hydrationMl: 2000, sweatLossMl: null },
		];
		renderWith("activity", used);
		expect(
			within(screen.getByRole("table", { name: "Fluids" }))
				.getAllByRole("columnheader")
				.map((c) => c.textContent),
		).toEqual(["Date", "Hydration (ml)", "Sweat loss (ml)"]);
	});

	it("leaves the Fluids chart out when Hydration is all zero and Sweat loss is empty", () => {
		renderWith("activity", [{ ...emptyDay("2026-11-10"), hydrationMl: 0, steps: 5000 }]);

		expect(screen.queryByRole("heading", { level: 3, name: "Fluids" })).not.toBeInTheDocument();
		expect(screen.getByText(/^No data in this range: .*Fluids/)).toBeInTheDocument();
	});

	it("draws the short sleep line at the threshold, and none when it is unknown", () => {
		const { unmount } = renderWith("sleep", wellnessResponse([]).days, { shortSleepHours: 6 });

		expect(within(screen.getByRole("list", { name: "Sleep duration references" })).getByText("Short sleep: 6.0 h")).toBeInTheDocument();
		unmount();

		renderWith("sleep", wellnessResponse([]).days, { shortSleepHours: null });
		expect(screen.queryByRole("list", { name: "Sleep duration references" })).not.toBeInTheDocument();
	});

	it("draws the ACWR optimal band", () => {
		renderView("vo2");

		expect(within(screen.getByRole("list", { name: "Acute:chronic workload ratio references" })).getByText("Optimal: 0.80\u20131.50 ratio")).toBeInTheDocument();
	});

	it("takes the steps 7-day mean over calendar days, null with fewer than 4 readings in the window", () => {
		const days = [
			["2026-11-01", 1000],
			["2026-11-02", 2000],
			["2026-11-03", 3000],
			["2026-11-04", 4000],
			["2026-11-20", 9000],
		].map(([date, steps]) => ({ ...emptyDay(String(date)), steps: Number(steps) }));
		renderWith("activity", days);

		const rows = within(screen.getByRole("table", { name: "Steps" })).getAllByRole("row");
		const cells = (row: HTMLElement) =>
			within(row)
				.getAllByRole("cell")
				.map((cell) => cell.textContent);
		expect(
			within(rows[0])
				.getAllByRole("columnheader")
				.map((c) => c.textContent),
		).toEqual(["Date", "Steps (steps)", "7-day mean (steps)"]);
		expect(cells(rows[3])).toEqual(["Tue, Nov 3", "3000", "\u2014"]);
		expect(cells(rows[4])).toEqual(["Wed, Nov 4", "4000", "2500"]);
		expect(cells(rows[5])).toEqual(["Fri, Nov 20", "9000", "\u2014"]);
	});

	it("ends the steps window after 7 calendar days: a reading on day 8 is outside it", () => {
		const days = [
			["2026-11-01", 1000],
			["2026-11-02", 2000],
			["2026-11-03", 3000],
			["2026-11-08", 4000],
		].map(([date, steps]) => ({ ...emptyDay(String(date)), steps: Number(steps) }));
		renderWith("activity", days);

		const rows = within(screen.getByRole("table", { name: "Steps" })).getAllByRole("row");
		const cells = (row: HTMLElement) =>
			within(row)
				.getAllByRole("cell")
				.map((cell) => cell.textContent);
		expect(cells(rows[4])).toEqual(["Sun, Nov 8", "4000", "\u2014"]);
	});

	it("starts the steps window 6 days back: a fourth reading on the first day of the 7 still counts", () => {
		const days = [
			["2026-11-02", 2000],
			["2026-11-03", 3000],
			["2026-11-04", 4000],
			["2026-11-08", 8000],
		].map(([date, steps]) => ({ ...emptyDay(String(date)), steps: Number(steps) }));
		renderWith("activity", days);

		const rows = within(screen.getByRole("table", { name: "Steps" })).getAllByRole("row");
		expect(
			within(rows[4])
				.getAllByRole("cell")
				.map((cell) => cell.textContent),
		).toEqual(["Sun, Nov 8", "8000", "4250"]);
	});

	// passes-at-base: guards the O(N) trailing-mean rewrite (the drawn values are the same today); its red proof is the falsifier's window-shift experiment
	// Rendering 800 rows in jsdom takes ~740ms unloaded and can exceed Vitest's 5000ms default under heavy parallel CPU load.
	it("draws the steps 7-day mean over a multi-year range", { timeout: 15000 }, () => {
		const start = "2024-01-01";
		const days = Array.from({ length: 800 }, (_, index) => ({ ...emptyDay(addDays(start, index)), steps: index === 397 ? null : 1000 + index }));
		renderWith("activity", days);

		const rows = within(screen.getByRole("table", { name: "Steps" })).getAllByRole("row");
		const cells = (row: number) =>
			within(rows[row])
				.getAllByRole("cell")
				.map((cell) => cell.textContent);
		expect(cells(3)).toEqual([formatLocalDay(addDays(start, 2)), "1002", "\u2014"]);
		expect(cells(397)).toEqual([formatLocalDay(addDays(start, 396)), "1396", "1393"]);
		expect(cells(401)).toEqual([formatLocalDay(addDays(start, 400)), "1400", "1397"]);
	});

	/** The cells of one body row of a chart's sr-only table. */
	function cellsOf(title: string, row: number): string[] {
		const rows = within(screen.getByRole("table", { name: title })).getAllByRole("row");
		return within(rows[row])
			.getAllByRole("cell")
			.map((cell) => cell.textContent);
	}

	it("takes the 7-day max HR peak over calendar days, skipping a null day and nulling under 4 readings in the window", () => {
		const days = [{ ...emptyDay("2026-11-01"), maxHrBpm: 150 }, { ...emptyDay("2026-11-02"), maxHrBpm: 160 }, { ...emptyDay("2026-11-03"), maxHrBpm: 170 }, emptyDay("2026-11-04"), { ...emptyDay("2026-11-20"), maxHrBpm: 155 }];
		renderWith("vitals", days);

		expect(
			within(screen.getByRole("table", { name: "Maximum heart rate" }))
				.getAllByRole("columnheader")
				.map((c) => c.textContent),
		).toEqual(["Date", "Max HR (bpm)", "7-day peak (bpm)"]);
		expect(cellsOf("Maximum heart rate", 3)).toEqual(["Tue, Nov 3", "170", "\u2014"]);
		expect(cellsOf("Maximum heart rate", 4)).toEqual(["Wed, Nov 4", "\u2014", "\u2014"]);
		expect(cellsOf("Maximum heart rate", 5)).toEqual(["Fri, Nov 20", "155", "\u2014"]);
	});

	it("ends the 7-day peak window after 7 calendar days: a reading on day 8 leaves the window", () => {
		const days = [
			["2026-11-01", 300],
			["2026-11-02", 110],
			["2026-11-03", 120],
			["2026-11-07", 130],
			["2026-11-08", 200],
		].map(([date, maxHrBpm]) => ({ ...emptyDay(String(date)), maxHrBpm: Number(maxHrBpm) }));
		renderWith("vitals", days);

		expect(cellsOf("Maximum heart rate", 4)).toEqual(["Sat, Nov 7", "130", "300"]);
		expect(cellsOf("Maximum heart rate", 5)).toEqual(["Sun, Nov 8", "200", "200"]);
	});

	it("counts a strictly rising week as seven readings, not as the one deque entry it leaves", () => {
		const days = Array.from({ length: 7 }, (_, index) => ({ ...emptyDay(addDays("2026-11-01", index)), maxHrBpm: 100 + index }));
		renderWith("vitals", days);

		expect(cellsOf("Maximum heart rate", 3)).toEqual(["Tue, Nov 3", "102", "\u2014"]);
		expect(cellsOf("Maximum heart rate", 7)).toEqual(["Sat, Nov 7", "106", "106"]);
	});

	// Rendering 800 rows in jsdom takes ~740ms unloaded and can exceed Vitest's 5000ms default under heavy parallel CPU load.
	it("draws the 7-day max HR peak over a multi-year range", { timeout: 15000 }, () => {
		const start = "2024-01-01";
		const days = Array.from({ length: 800 }, (_, index) => ({ ...emptyDay(addDays(start, index)), maxHrBpm: 120 + index }));
		renderWith("vitals", days);

		expect(cellsOf("Maximum heart rate", 3)).toEqual([formatLocalDay(addDays(start, 2)), "122", "\u2014"]);
		expect(cellsOf("Maximum heart rate", 401)).toEqual([formatLocalDay(addDays(start, 400)), "520", "520"]);
	});

	it("ends the Max HR headline at the last complete day with today, keeping the day on the plot and in the table", () => {
		const days = [150, 160, 170].map((maxHrBpm, index) => ({ ...emptyDay(`2026-11-1${index}`), maxHrBpm }));
		const { container } = renderWith("vitals", days, { today: "2026-11-12" });

		const figure = screen.getByRole("heading", { level: 3, name: "Maximum heart rate" }).closest("figure") as HTMLElement;
		expect(within(figure).getByText("Max HR 160 bpm · avg 155")).toBeInTheDocument();
		expect(within(screen.getByRole("table", { name: "Maximum heart rate" })).getAllByRole("row")).toHaveLength(4);
		expect(container.querySelectorAll(".recharts-line-dots circle")).toHaveLength(3);
	});

	it("leaves the headline over every day on a chart without completeDaysOnly even with today", () => {
		const days = [1000, 2000, 3000].map((steps, index) => ({ ...emptyDay(`2026-11-1${index}`), steps }));
		renderWith("activity", days, { today: "2026-11-12" });

		const figure = screen.getByRole("heading", { level: 3, name: "Steps" }).closest("figure") as HTMLElement;
		expect(within(figure).getByText("Steps 3000 steps · avg 2000.0")).toBeInTheDocument();
	});

	it("takes the mean of the two middle basal values on an even count", () => {
		const days = [1700, 1710, 1720, 1900].map((bmrKcal, index) => ({ ...emptyDay(`2026-11-1${index}`), bmrKcal, activeKcal: 500 }));
		renderWith("activity", days);

		expect(screen.getByText("Basal median 1,715 kcal")).toBeInTheDocument();
	});

	it("notes the median of the basal energy in the Energy header", () => {
		const days = [1700, 1712, 1900].map((bmrKcal, index) => ({ ...emptyDay(`2026-11-1${index}`), bmrKcal, activeKcal: 500 }));
		renderWith("activity", days);

		const figure = screen.getByRole("heading", { level: 3, name: "Energy" }).closest("figure");
		expect(within(figure as HTMLElement).getByText("Basal median 1,712 kcal")).toHaveClass("text-muted");
	});

	it("colours the Phase cell like its band and keeps the text", () => {
		renderView("vo2");

		const phases = screen.getByRole("table", { name: "VO2 phases" });
		expect(within(phases).getByText("Improvement")).toHaveClass("text-good");
		expect(within(phases).getByText("Decline")).toHaveClass("text-bad");
	});

	it("puts the unit under a short header", () => {
		renderView("sleep");

		const header = within(screen.getByRole("table", { name: "Daily wellness" })).getByRole("columnheader", { name: /^Deep/ });
		expect(header).toHaveTextContent("Deep%");
	});

	it("hides the days whose acclimation is zero or empty, and counts them on the checkbox", () => {
		const days = [{ ...emptyDay("2026-11-10"), heatAcclimationPercent: 12 }, { ...emptyDay("2026-11-11"), heatAcclimationPercent: 0, altitudeAcclimationPercent: 0 }, emptyDay("2026-11-12")];
		renderWith("acclimation", days);

		expect(screen.getByRole("checkbox", { name: "Hide 2 days without data" })).toBeChecked();
		const table = screen.getByRole("table", { name: "Daily wellness" });
		expect(within(table).getByText("Tue, Nov 10")).toBeInTheDocument();
		expect(within(table).queryByText("Wed, Nov 11")).not.toBeInTheDocument();
	});

	it("renders the load focus card with the latest day's feedback and no floating duplicate caption", () => {
		const base = wellnessResponse([]);
		const loadDay = {
			loadAerobicLow: 412,
			loadAerobicLowTargetMin: 300,
			loadAerobicLowTargetMax: 600,
			loadAerobicHigh: 700,
			loadAerobicHighTargetMin: 400,
			loadAerobicHighTargetMax: 650,
			loadAnaerobic: 20,
			loadAnaerobicTargetMin: 10,
			loadAnaerobicTargetMax: 50,
		};
		const days = [{ ...emptyDay("2026-11-10"), ...loadDay, loadBalanceFeedback: "AEROBIC_LOW_FOCUS" }, { ...emptyDay("2026-11-11"), ...loadDay, loadBalanceFeedback: "ANAEROBIC_SHORTAGE" }, emptyDay("2026-11-12")];
		render(<WellnessView family="load" onFamilyChange={() => undefined} data={{ ...base, days }} />);

		const card = within(screen.getByRole("region", { name: "Load focus" }));
		expect(card.getByRole("heading", { level: 3, name: "Load focus" })).toHaveClass("text-sm", "font-medium");
		expect(card.getByText("Wed, Nov 11")).toHaveClass("text-secondary", "text-sm", "tabular-nums");
		expect(card.getByText("Anaerobic shortage")).toHaveClass("text-base", "font-semibold");
		const rows = card.getAllByRole("img");
		expect(rows).toHaveLength(3);
		expect(rows[0].parentElement).toHaveClass("@container", "flex", "flex-col", "gap-2");
		expect(card.getByText("Optimal range")).toBeInTheDocument();
		expect(screen.queryByText(/^Load focus,/)).not.toBeInTheDocument();
	});

	it("shows no load focus card or caption when a day has a phrase without values and targets", () => {
		const base = wellnessResponse([]);
		const days = [{ ...emptyDay("2026-11-11"), loadBalanceFeedback: "ANAEROBIC_SHORTAGE" }, emptyDay("2026-11-12")];
		render(<WellnessView family="load" onFamilyChange={() => undefined} data={{ ...base, days }} />);

		expect(screen.queryByRole("heading", { level: 3, name: "Load focus" })).not.toBeInTheDocument();
		expect(screen.queryByText(/^Load focus,/)).not.toBeInTheDocument();
	});

	it("shows no load focus caption when no day has a phrase", () => {
		renderView("load");

		expect(screen.queryByText(/^Load focus,/)).not.toBeInTheDocument();
	});

	it("draws the four load charts, each band named in the sr table, and chips the ACWR status", () => {
		const base = wellnessResponse([]);
		const full = {
			loadAerobicLow: 310,
			loadAerobicHigh: 200,
			loadAnaerobic: 40,
			loadAerobicLowTargetMin: 250.5,
			loadAerobicLowTargetMax: 400,
			acuteLoad: 640,
			acuteLoadOptimalMin: 500,
			acuteLoadOptimalMax: 700,
			acwrStatus: "VERY_HIGH",
		};
		const days = [
			{ ...emptyDay("2026-11-10"), ...full },
			{ ...emptyDay("2026-11-11"), ...full },
		];
		const { container } = render(<WellnessView family="load" onFamilyChange={() => undefined} data={{ ...base, days }} />);

		expect(screen.getAllByRole("heading", { level: 3 }).map((heading) => heading.textContent)).toEqual(["Anaerobic", "High aerobic", "Low aerobic", "Acute load"]);
		const low = within(screen.getByRole("table", { name: "Low aerobic" }));
		expect(low.getAllByText("251–400")[0]).toBeInTheDocument();
		expect(within(screen.getByRole("table", { name: "Acute load" })).getAllByText("500–700")[0]).toBeInTheDocument();
		expect([...container.querySelectorAll(".recharts-area-area")].filter((area) => (area.getAttribute("d") ?? "") !== "")).toHaveLength(2);
		expect(within(screen.getByRole("table", { name: "Daily wellness" })).getAllByText("Very high")[0]).toHaveClass("rounded-full", "text-bad");
	});

	it("carries the HRV band and the status in the sr table", () => {
		const base = wellnessResponse([]);
		const days = [{ ...emptyDay("2026-11-10"), hrvLastNightMs: 55, hrv7dAvgMs: 53, hrvStatus: "BALANCED", hrvBaselineBalancedLowMs: 45, hrvBaselineBalancedUpperMs: 60, hrvBaselineLowUpperMs: 40 }];
		render(<WellnessView family="recovery" onFamilyChange={() => undefined} data={{ ...base, days }} />);

		const table = within(screen.getByRole("table", { name: "Heart rate variability" }));
		expect(table.getAllByRole("columnheader").map((c) => c.textContent)).toEqual(["Date", "Overnight HRV (ms)", "7-day average (ms)", "Low threshold (ms)", "Balanced range (ms)"]);
		expect(table.getByText("55 (Balanced)")).toBeInTheDocument();
		expect(table.getByText("45–60")).toBeInTheDocument();
		expect(screen.getByRole("list", { name: "Heart rate variability point colours" })).toHaveTextContent("Balanced");
	});

	it.each(wellnessFamilies.map((family) => family.id))("draws the day tags as markers on every chart of the %s family", (id) => {
		const family = wellnessFamilies.find((candidate) => candidate.id === id)!;
		const keys = family.charts.flatMap((chart) => [...chart.series.map((s) => s.source), ...(chart.ranges ?? []).flatMap((r) => [r.low, r.high])]);
		const days = ["2026-11-10", "2026-11-11", "2026-11-12"].map((date) => ({ ...emptyDay(date), ...Object.fromEntries(keys.map((key) => [key, 1] as const)) }) as DailyWellnessDto);
		renderWith(id, days, {
			dayTags: [
				{ date: "2026-11-11", tags: ["illness", "fast"] },
				{ date: "2026-12-01", tags: ["race"] },
			],
		});

		const titles = [...(id === "vo2" ? ["VO2 max"] : []), ...family.charts.map((chart) => chart.title)];
		for (const title of titles) {
			expect(
				within(screen.getByRole("list", { name: `${title} markers` }))
					.getAllByRole("listitem")
					.map((item) => item.textContent),
			).toEqual(["Wed, Nov 11: Illness, Fast"]);
		}
		expect(screen.getAllByText("Tagged day")).toHaveLength(titles.length);
	});
});
