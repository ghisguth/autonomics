import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { TimeSeriesChart } from "./TimeSeriesChart";
import type { ChartMarkers, ChartPoint, ChartRange, ChartReference, ChartSeries } from "./types";

const series: ChartSeries[] = [{ key: "km", label: "Distance", color: 1, kind: "bar" }];
const data: ChartPoint[] = [
	{ date: "2026-08-10", values: { km: 12.34 } },
	{ date: "2026-08-17", values: { km: null } },
	{ date: "2026-08-24", values: { km: 0 } },
];

describe("TimeSeriesChart", () => {
	beforeEach(() => {
		// Recharts keeps its initialDimension only when there is no ResizeObserver to measure the 0x0 jsdom box.
		vi.stubGlobal("ResizeObserver", undefined);
	});

	it("titles the chart and labels its role with the unit", () => {
		render(<TimeSeriesChart title="Training" unit="km" series={series} data={data} />);

		expect(screen.getByRole("heading", { name: "Training" })).toBeInTheDocument();
		expect(screen.getByRole("img", { name: "Training, Distance in km, 3 points" })).toBeInTheDocument();
	});

	it("has no legend for one series, which would only repeat the title, and one for series plus a range", () => {
		const alone = render(<TimeSeriesChart title="Training" unit="km" series={series} data={data} />);
		expect(alone.container.querySelector(".recharts-legend-wrapper")).toBeNull();
		alone.unmount();
		const range: ChartRange = { key: "band", label: "Target", low: "lo", high: "hi", tone: "good" };
		const withRange = render(<TimeSeriesChart title="Training" unit="km" series={series} ranges={[range]} data={data.map((point) => ({ ...point, values: { ...point.values, lo: 5, hi: 9 } }))} />);

		expect([...withRange.container.querySelectorAll(".recharts-legend-item-text")].map((item) => item.textContent)).toEqual(["Distance", "Target"]);
	});

	it("has a legend for two series and none when a status key replaces the only entry", () => {
		const two: ChartSeries[] = [...series, { key: "mean", label: "Mean", color: 2, kind: "line" }];
		const both = render(<TimeSeriesChart title="Training" unit="km" series={two} data={data} />);
		expect(both.container.querySelectorAll(".recharts-legend-item")).toHaveLength(2);
		both.unmount();
		const status = render(
			<TimeSeriesChart title="HRV" unit="ms" series={[{ key: "ms", label: "HRV", color: 2, kind: "point" }]} data={[{ date: "2026-08-10", values: { ms: 55 }, status: { ms: { tone: "good", label: "Balanced" } } }]} />,
		);

		expect(status.container.querySelector(".recharts-legend-wrapper")).toBeNull();
	});

	it("gives the screen reader a table with a dash for a missing value and a real zero", () => {
		render(<TimeSeriesChart title="Training" unit="km" series={series} data={data} />);

		const table = screen.getByRole("table", { name: "Training" });
		expect(table).not.toHaveClass("sr-only");
		expect(table.parentElement).toHaveClass("sr-only");
		expect(
			within(table)
				.getAllByRole("columnheader")
				.map((c) => c.textContent),
		).toEqual(["Date", "Distance (km)"]);
		const rows = within(table).getAllByRole("row").slice(1);
		expect(
			rows.map((row) =>
				within(row)
					.getAllByRole("cell")
					.map((c) => c.textContent),
			),
		).toEqual([
			["Mon, Aug 10", "12.3"],
			["Mon, Aug 17", "—"],
			["Mon, Aug 24", "0.0"],
		]);
	});

	it("shows an empty state when no point has a value", () => {
		render(<TimeSeriesChart title="Training" unit="km" series={series} data={[{ date: "2026-08-10", values: { km: null } }]} />);

		expect(screen.getByText("No data in this range")).toBeInTheDocument();
		expect(screen.queryByRole("img")).not.toBeInTheDocument();
	});

	it("shows an empty state for no points", () => {
		render(<TimeSeriesChart title="Training" unit="km" series={series} data={[]} />);

		expect(screen.getByText("No data in this range")).toBeInTheDocument();
	});

	it("draws a line series and a bar series from the series config", () => {
		const both: ChartSeries[] = [
			{ key: "a", label: "A", color: 2, kind: "line" },
			{ key: "b", label: "B", color: 3, kind: "bar" },
		];
		const { container } = render(
			<TimeSeriesChart
				title="Both"
				unit="ms"
				series={both}
				data={[
					{ date: "2026-08-10", values: { a: 1, b: 2 } },
					{ date: "2026-08-17", values: { a: 3, b: 4 } },
				]}
			/>,
		);

		expect(container.querySelector(".recharts-line")).not.toBeNull();
		expect(container.querySelector(".recharts-bar")).not.toBeNull();
	});

	it("names each band in the sr-only summary, clipped to the first and last day of the data", () => {
		const { container } = render(
			<TimeSeriesChart
				title="VO2 max"
				unit="ml/kg/min"
				series={series}
				data={data}
				bands={[
					{ from: "2026-07-01", to: "2026-08-20", tone: "good", label: "Improvement" },
					{ from: "2026-08-20", to: "2026-12-31", tone: "bad", label: "Decline" },
					{ from: "2026-01-01", to: "2026-02-01", tone: "neutral", label: "Plateau" },
					{ from: "2026-08-11", to: "2026-08-16", tone: "neutral", label: "Between" },
				]}
			/>,
		);

		const bands = screen.getByRole("list", { name: "VO2 max bands" });
		expect(bands.closest(".sr-only")).not.toBeNull();
		expect(
			within(bands)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Improvement: Aug 10–20", "Decline: Aug 20–24", "Between: Aug 11–16"]);
		expect([...container.querySelectorAll(".recharts-reference-area-rect")].map((rect) => rect.getAttribute("fill"))).toEqual(["var(--chart-band-positive)", "var(--chart-band-negative)", "var(--chart-band-neutral)"]);
	});

	it("places readings on the calendar: 1 day, 35 days, and one position for two readings of a day", () => {
		const { container } = render(
			<TimeSeriesChart
				title="Weight"
				unit="kg"
				series={[{ key: "kg", label: "Weight", color: 1, kind: "point" }]}
				data={[
					{ date: "2026-08-10", values: { kg: 80 } },
					{ date: "2026-08-11", values: { kg: 80.2 } },
					{ date: "2026-09-15", values: { kg: 79 } },
					{ date: "2026-09-15", values: { kg: 79.4 } },
				]}
			/>,
		);

		const cx = [...container.querySelectorAll(".recharts-line-dot")].map((dot) => Number(dot.getAttribute("cx")));
		expect(cx).toHaveLength(4);
		expect((cx[1] - cx[0]) * 35).toBeCloseTo(cx[2] - cx[1], 0);
		expect(cx[3]).toBe(cx[2]);
		const labels = [...container.querySelectorAll("text.recharts-cartesian-axis-tick-value[orientation='bottom']")].map((tick) => tick.textContent);
		expect(labels.length).toBeGreaterThan(1);
		expect(new Set(labels).size).toBe(labels.length);
	});

	it("shows the date of a one-day chart once", () => {
		const { container } = render(<TimeSeriesChart title="Weight" unit="kg" series={[{ key: "kg", label: "Weight", color: 1, kind: "point" }]} data={[{ date: "2026-08-10", values: { kg: 80 } }]} />);

		expect([...container.querySelectorAll("text.recharts-cartesian-axis-tick-value[orientation='bottom']")].map((tick) => tick.textContent)).toEqual(["Aug 10"]);
	});

	it("breaks a line at days with no data instead of drawing across them", () => {
		const { container } = render(
			<TimeSeriesChart
				title="HRV"
				unit="ms"
				series={[{ key: "ms", label: "HRV", color: 2, kind: "line" }]}
				data={[
					{ date: "2026-08-10", values: { ms: 50 } },
					{ date: "2026-08-11", values: { ms: 52 } },
					{ date: "2026-09-15", values: { ms: 48 } },
				]}
			/>,
		);

		const curves = container.querySelectorAll(".recharts-line-curve");
		expect(curves).toHaveLength(1);
		// One segment for Aug 10-11 and a separate move-to for Sep 15: never one path through all three.
		expect((curves[0].getAttribute("d") ?? "").match(/M/g)).toHaveLength(2);
	});

	it("mutes a partial bar, leaves the others, and keeps every bar inside the plot", () => {
		const { container } = render(
			<TimeSeriesChart
				title="Training"
				unit="km"
				series={series}
				stepDays={7}
				data={[
					{ date: "2026-08-10", values: { km: 14.3 } },
					{ date: "2026-08-17", values: { km: 30 }, partial: "clipped Aug 17–19 · 3d" },
					{ date: "2026-08-24", values: { km: 20 } },
				]}
			/>,
		);

		const bars = [...container.querySelectorAll(".recharts-bar-rectangle path, .recharts-bar-rectangle rect")];
		expect(bars).toHaveLength(3);
		const left = Number(container.querySelector(".recharts-cartesian-axis-line")?.getAttribute("x1"));
		for (const bar of bars) {
			expect(Number(bar.getAttribute("width"))).toBeGreaterThan(0);
			expect(Number(bar.getAttribute("x"))).toBeGreaterThanOrEqual(left);
		}
		expect(bars.map((bar) => bar.getAttribute("fill-opacity"))).toEqual(["1", "0.4", "1"]);
	});

	it("draws a partial line point hollow and a plain joined one not at all", () => {
		const { container } = render(
			<TimeSeriesChart
				title="HRV"
				unit="ms"
				series={[{ key: "ms", label: "HRV", color: 2, kind: "line" }]}
				stepDays={7}
				data={[
					{ date: "2026-08-10", values: { ms: 50 } },
					{ date: "2026-08-17", values: { ms: 52 } },
					{ date: "2026-08-24", values: { ms: 48 }, partial: "clipped Aug 24–26 · 3d" },
				]}
			/>,
		);

		const dots = [...container.querySelectorAll(".recharts-line-dot")];
		expect(dots).toHaveLength(1);
		expect(dots[0].getAttribute("fill")).toBe("var(--surface)");
		expect(dots[0].getAttribute("stroke")).toBe("var(--chart-2)");
	});

	it("names a partial point in the sr-only date cell", () => {
		render(<TimeSeriesChart title="Training" unit="km" series={series} data={[{ date: "2026-08-10", values: { km: 14.3 }, partial: "clipped Aug 14–16 · 3d" }]} />);

		expect(within(screen.getByRole("table", { name: "Training" })).getByText("Mon, Aug 10 (clipped Aug 14–16 · 3d)")).toBeInTheDocument();
	});

	it("draws a dot for each of two readings on one day of a line, after a gap and mid-line", () => {
		const line: ChartSeries[] = [{ key: "kg", label: "Weight", color: 1, kind: "line" }];
		const dots = (days: string[]) => {
			const { container } = render(<TimeSeriesChart title="Weight" unit="kg" series={line} data={days.map((date, i) => ({ date, values: { kg: 80 + i } }))} />);
			return [...container.querySelectorAll(".recharts-line-dot")].map((dot) => Number(dot.getAttribute("cx")));
		};

		const afterGap = dots(["2026-08-10", "2026-09-15", "2026-09-15"]);
		expect(afterGap).toHaveLength(3);
		expect(afterGap[2]).toBe(afterGap[1]);
		const midLine = dots(["2026-08-10", "2026-08-11", "2026-08-11", "2026-08-12"]);
		expect(midLine).toHaveLength(2);
		expect(midLine[1]).toBe(midLine[0]);
	});

	it("rejects a series key the rows own", () => {
		const error = vi.spyOn(console, "error").mockImplementation(() => undefined);
		expect(() => render(<TimeSeriesChart title="X" unit="u" series={[{ key: "day", label: "X", color: 1, kind: "line" }]} data={data} />)).toThrow("may not be one of");
		error.mockRestore();
	});

	it("renders two sr-only rows for two points of one date without a key warning", () => {
		const error = vi.spyOn(console, "error").mockImplementation(() => undefined);
		render(
			<TimeSeriesChart
				title="Weight"
				unit="kg"
				series={series}
				data={[
					{ date: "2026-08-10", values: { km: 80.1 } },
					{ date: "2026-08-10", values: { km: 79.9 } },
				]}
			/>,
		);

		expect(within(screen.getByRole("table", { name: "Weight" })).getAllByRole("row")).toHaveLength(3);
		expect(error).not.toHaveBeenCalled();
		error.mockRestore();
	});

	it("fits the y axis of a line-only chart to its data and keeps zero for bars", () => {
		const lines: ChartSeries[] = [{ key: "hr", label: "HR", color: 1, kind: "line" }];
		const rows = [
			{ date: "2026-08-10", values: { hr: 44 } },
			{ date: "2026-08-11", values: { hr: 52 } },
		];
		const fitted = render(<TimeSeriesChart title="HR" unit="bpm" series={lines} data={rows} />);
		const lineTicks = [...fitted.container.querySelectorAll("text.recharts-cartesian-axis-tick-value[orientation='left']")].map((tick) => Number(tick.textContent));
		fitted.unmount();
		const barred = render(<TimeSeriesChart title="HR" unit="bpm" series={[{ ...lines[0], kind: "bar" }]} data={rows} />);
		const barTicks = [...barred.container.querySelectorAll("text.recharts-cartesian-axis-tick-value[orientation='left']")].map((tick) => Number(tick.textContent));

		expect(Math.min(...lineTicks)).toBeGreaterThanOrEqual(43);
		expect(Math.min(...barTicks)).toBe(0);
	});

	it("sizes a fitted whole-number axis from its two-digit ticks, with no room for a unit label", () => {
		const lines: ChartSeries[] = [{ key: "hr", label: "HR", color: 1, kind: "line" }];
		const { container } = render(
			<TimeSeriesChart
				title="HR"
				unit="bpm"
				series={lines}
				data={[
					{ date: "2026-08-10", values: { hr: 44 } },
					{ date: "2026-08-11", values: { hr: 52 } },
				]}
			/>,
		);

		expect(container.querySelector("text.recharts-cartesian-axis-tick-value[orientation='left']")?.getAttribute("width")).toBe("23");
		expect(container.querySelector(".recharts-label")).toBeNull();
	});

	it("uses a circle legend icon for a point series", () => {
		const points: ChartSeries[] = [{ key: "v", label: "Measured", color: 2, kind: "point" }];
		const { container } = render(<TimeSeriesChart title="VO2" unit="ml/kg/min" series={[...points, { key: "mean", label: "Mean", color: 1, kind: "line" }]} data={[{ date: "2026-08-10", values: { v: 50 } }]} />);

		expect(container.querySelector(".recharts-legend-item .recharts-symbols")?.getAttribute("d")).toContain("A");
	});

	it("draws a point series as dots with an invisible line", () => {
		const points: ChartSeries[] = [{ key: "v", label: "Measured", color: 2, kind: "point" }];
		const { container } = render(
			<TimeSeriesChart
				title="VO2"
				unit="ml/kg/min"
				series={points}
				data={[
					{ date: "2026-08-10", values: { v: 50 } },
					{ date: "2026-08-11", values: { v: null } },
					{ date: "2026-08-12", values: { v: 51 } },
				]}
			/>,
		);

		const dots = container.querySelectorAll(".recharts-line-dots circle");
		expect(dots).toHaveLength(2);
		expect(dots[0].getAttribute("fill")).toBe("var(--chart-2)");
		expect(dots[0].getAttribute("r")).toBe("3");
		const path = container.querySelector(".recharts-line-curve");
		expect(Number(path?.getAttribute("stroke-width") ?? 0)).toBe(0);
		expect(Number(path?.getAttribute("stroke-opacity") ?? 0)).toBe(0);
	});

	it("draws a dot only for a line value without a neighbour on either side", () => {
		const lines: ChartSeries[] = [{ key: "bp", label: "BP", color: 4, kind: "line" }];
		const { container } = render(
			<TimeSeriesChart
				title="BP"
				unit="mmHg"
				series={lines}
				data={[
					{ date: "2026-08-10", values: { bp: 120 } },
					{ date: "2026-08-11", values: { bp: null } },
					{ date: "2026-08-12", values: { bp: 118 } },
					{ date: "2026-08-13", values: { bp: 119 } },
				]}
			/>,
		);

		expect(container.querySelectorAll(".recharts-line-dots circle")).toHaveLength(1);
	});

	it("sizes the y axis from the formatted ticks: 14.5k is narrower than its five digits", () => {
		const steps: ChartSeries[] = [{ key: "steps", label: "Steps", color: 1, kind: "bar" }];
		const wide = render(<TimeSeriesChart title="Steps" unit="steps" series={steps} data={[{ date: "2026-08-10", values: { steps: 14_500 } }]} />);
		const widthOf = (container: HTMLElement) => Number(container.querySelector("text.recharts-cartesian-axis-tick-value[orientation='left']")?.getAttribute("width"));
		const wideWidth = widthOf(wide.container);
		wide.unmount();
		const narrow = render(<TimeSeriesChart title="Steps" unit="steps" series={steps} data={[{ date: "2026-08-10", values: { steps: 9 } }]} />);

		// "14.5k" and a possible round-up digit: 6 chars; "9" and the round-up digit: 2 chars.
		expect(wideWidth).toBe(53);
		expect(widthOf(narrow.container)).toBe(23);
		expect(wideWidth).toBeGreaterThan(widthOf(narrow.container));
	});
});

describe("TimeSeriesChart y ticks", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	const lines: ChartSeries[] = [{ key: "v", label: "VO2", color: 1, kind: "line" }];
	const render2 = (values: number[]) => render(<TimeSeriesChart title="VO2" unit="ml/kg/min" series={lines} data={values.map((v, i) => ({ date: `2026-08-${String(10 + i).padStart(2, "0")}`, values: { v } }))} />);
	const tickNodes = (container: HTMLElement) => [...container.querySelectorAll("text.recharts-cartesian-axis-tick-value[orientation='left']")];

	it("draws whole-number ticks for a span of 2 or more", () => {
		const { container } = render2([50.2, 51, 52.2]);

		expect(tickNodes(container).map((tick) => tick.textContent)).toEqual(["50.0", "51.0", "52.0", "53.0"]);
	});

	it("draws 0.1-step ticks for a span below 2", () => {
		const { container } = render2([1.31, 1.5, 1.72]);

		const ticks = tickNodes(container).map((tick) => Number(tick.textContent));
		expect(ticks.length).toBeGreaterThan(1);
		expect(ticks.every((tick) => Math.abs(tick * 10 - Math.round(tick * 10)) < 1e-9)).toBe(true);
	});

	it("thins a wide whole-number span to whole ticks", () => {
		const { container } = render2([40, 120]);

		const ticks = tickNodes(container).map((tick) => Number(tick.textContent));
		expect(ticks.length).toBeLessThanOrEqual(7);
		expect(ticks.every(Number.isInteger)).toBe(true);
	});

	it("sizes the axis from the widest drawn tick", () => {
		const { container } = render2([1.31, 1.5, 1.72]);

		const nodes = tickNodes(container);
		const widest = Math.max(...nodes.map((tick) => (tick.textContent ?? "").length));
		expect(Number(nodes[0].getAttribute("width"))).toBeGreaterThanOrEqual(widest * 7.5);
	});
});

describe("TimeSeriesChart header", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	const bpm: ChartSeries[] = [{ key: "bpm", label: "Resting HR", color: 1, kind: "line" }];
	const days = (values: (number | null)[]): ChartPoint[] => values.map((bpm, index) => ({ date: `2026-08-${String(10 + index).padStart(2, "0")}`, values: { bpm } }));
	const header = (container: HTMLElement) => container.querySelector("figcaption")?.textContent;

	it("shows the latest value with its unit and the range average", () => {
		const { container } = render(<TimeSeriesChart title="Resting heart rate" unit="bpm" series={bpm} data={days([46, 44, 42, null])} />);

		expect(header(container)).toBe("Resting heart rate42 bpm · avg 44.0");
	});

	it("adds the note as a muted span after the header value", () => {
		const { container } = render(<TimeSeriesChart title="Resting heart rate" unit="bpm" series={bpm} data={days([46, 44, 42, null])} note="Basal median 1,712 kcal" />);

		expect(header(container)).toBe("Resting heart rate42 bpm · avg 44.0Basal median 1,712 kcal");
		expect(screen.getByText("Basal median 1,712 kcal")).toHaveClass("text-muted");
		expect(screen.getByText("42 bpm · avg 44.0").tagName).toBe("SPAN");
	});

	it("shows no note on an empty chart", () => {
		render(<TimeSeriesChart title="Resting heart rate" unit="bpm" series={bpm} data={days([null, null])} note="Basal median 1,712 kcal" />);

		expect(screen.queryByText("Basal median 1,712 kcal")).not.toBeInTheDocument();
	});

	it("names the lead series when there are two or more, and skips a dashed one", () => {
		const two: ChartSeries[] = [
			{ key: "low", label: "Floor", color: 3, kind: "line", dashed: true },
			{ key: "bpm", label: "Charged", color: 2, kind: "line" },
			{ key: "x", label: "Drained", color: 5, kind: "line" },
		];
		const { container } = render(<TimeSeriesChart title="Battery" unit="points" series={two} data={days([78, 50]).map((point) => ({ date: point.date, values: { ...point.values, low: 5, x: 9 } }))} />);

		expect(header(container)).toBe("Battery" + "Charged 50 points · avg 64.0");
	});

	it("skips partial points and groups values of 10,000 or more", () => {
		const steps: ChartSeries[] = [{ key: "steps", label: "Steps", color: 1, kind: "bar" }];
		const { container } = render(
			<TimeSeriesChart
				title="Steps"
				unit="steps"
				series={steps}
				stepDays={7}
				data={[
					{ date: "2026-08-10", values: { steps: 12345 } },
					{ date: "2026-08-17", values: { steps: 10000 } },
					{ date: "2026-08-24", values: { steps: 100 }, partial: "clipped Aug 24-26 · 3d" },
				]}
			/>,
		);

		expect(header(container)).toBe("Steps10,000 steps · avg 11,172.5");
	});

	it("keeps the title and the empty message, with no value, for an empty chart", () => {
		const { container } = render(<TimeSeriesChart title="Resting heart rate" unit="bpm" series={bpm} data={days([null, null])} />);

		expect(header(container)).toBe("Resting heart rate");
		expect(screen.getByText("No data in this range")).toBeInTheDocument();
	});

	it("has no unit anywhere else on the y axis", () => {
		const { container } = render(<TimeSeriesChart title="Resting heart rate" unit="bpm" series={bpm} data={days([46, 44])} />);

		expect(container.querySelector(".recharts-label")).toBeNull();
		expect([...container.querySelectorAll("svg text")].filter((node) => node.textContent?.includes("bpm"))).toHaveLength(0);
	});
});

describe("TimeSeriesChart references", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	const bpm: ChartSeries[] = [{ key: "bpm", label: "Resting HR", color: 1, kind: "line" }];
	const data: ChartPoint[] = [
		{ date: "2026-08-10", values: { bpm: 44 } },
		{ date: "2026-08-11", values: { bpm: 52 } },
	];
	const refs: ChartReference[] = [
		{ kind: "band", from: 30, to: 36, label: "Athlete range", tone: "good" },
		{ kind: "line", value: 70, label: "Alert" },
	];
	const ticks = (container: HTMLElement) => [...container.querySelectorAll("text.recharts-cartesian-axis-tick-value[orientation='left']")].map((tick) => Number(tick.textContent));

	it("draws a constant band and a dashed labelled line in the plot", () => {
		const { container } = render(<TimeSeriesChart title="Resting heart rate" unit="bpm" series={bpm} data={data} references={refs} />);

		expect(container.querySelector(".recharts-reference-area-rect")?.getAttribute("fill")).toBe("var(--chart-band-positive)");
		expect(container.querySelector(".recharts-reference-line-line")?.getAttribute("stroke-dasharray")).toBe("4 4");
		const texts = [...container.querySelectorAll("svg text")].map((node) => node.textContent);
		expect(texts).toContain("Alert");
		expect(texts).toContain("Athlete range");
	});

	it("keeps every reference inside the y domain", () => {
		const plain = ticks(render(<TimeSeriesChart title="R" unit="bpm" series={bpm} data={data} />).container);
		cleanup();
		const withRefs = ticks(render(<TimeSeriesChart title="R" unit="bpm" series={bpm} data={data} references={refs} />).container);

		expect(Math.min(...plain)).toBeGreaterThan(36);
		expect(Math.max(...plain)).toBeLessThan(70);
		expect(Math.min(...withRefs)).toBeLessThanOrEqual(30);
		expect(Math.max(...withRefs)).toBeGreaterThanOrEqual(70);
	});

	it("keeps a reference above the bars visible too", () => {
		const bars: ChartSeries[] = [{ key: "bpm", label: "Steps", color: 1, kind: "bar" }];
		const { container } = render(<TimeSeriesChart title="R" unit="bpm" series={bars} data={data} references={[{ kind: "line", value: 90, label: "Goal" }]} />);

		expect(Math.max(...ticks(container))).toBeGreaterThanOrEqual(90);
	});

	it("is no legend entry and is listed for the screen reader", () => {
		const { container } = render(<TimeSeriesChart title="Resting heart rate" unit="bpm" series={bpm} data={data} references={refs} />);

		expect(container.querySelector(".recharts-legend-wrapper")).toBeNull();
		const list = screen.getByRole("list", { name: "Resting heart rate references" });
		expect(list).toHaveClass("sr-only");
		expect(
			within(list)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Athlete range: 30–36 bpm", "Alert: 70 bpm"]);
	});

	it("draws no reference list or shapes without references", () => {
		const { container } = render(<TimeSeriesChart title="R" unit="bpm" series={bpm} data={data} />);

		expect(screen.queryByRole("list", { name: "R references" })).not.toBeInTheDocument();
		expect(container.querySelector(".recharts-reference-line")).toBeNull();
	});
});

describe("TimeSeriesChart y tick text", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	const line = (unit: string, values: number[]) =>
		render(<TimeSeriesChart title="T" unit={unit} series={[{ key: "v", label: "V", color: 1, kind: "line" }]} data={values.map((v, i) => ({ date: `2026-08-${String(10 + i).padStart(2, "0")}`, values: { v } }))} />);
	const ticks = (container: HTMLElement) => [...container.querySelectorAll("text.recharts-cartesian-axis-tick-value[orientation='left']")].map((tick) => tick.textContent);

	it("prints kg with one decimal on halves", () => {
		expect(ticks(line("kg", [19.8, 21.2]).container)).toEqual(["20.0", "20.5", "21.0"]);
	});

	it("prints bpm as whole numbers, also at a span under 2", () => {
		expect(ticks(line("bpm", [44, 52]).container)).toEqual(["44", "46", "48", "50", "52"]);
		const narrow = ticks(line("bpm", [60.2, 61.1]).container);
		expect(narrow).toEqual(["60", "61", "62"]);
		expect(new Set(narrow).size).toBe(narrow.length);
	});

	it("prints a ratio with two decimals", () => {
		expect(ticks(line("ratio", [1.1, 1.5]).container).every((tick) => /^\d\.\d\d$/.test(tick ?? ""))).toBe(true);
	});

	it("never prints two equal ticks on a whole-number bar axis with a small top", () => {
		const steps: ChartSeries[] = [{ key: "steps", label: "Steps", color: 1, kind: "bar" }];
		const { container } = render(<TimeSeriesChart title="Steps" unit="steps" series={steps} data={[{ date: "2026-08-10", values: { steps: 3 } }]} />);

		const texts = ticks(container);
		expect(texts.length).toBeGreaterThan(1);
		expect(new Set(texts).size).toBe(texts.length);
	});

	it("prints ticks from 10,000 as k, a bar axis too", () => {
		const steps: ChartSeries[] = [{ key: "steps", label: "Steps", color: 1, kind: "bar" }];
		const { container } = render(<TimeSeriesChart title="Steps" unit="steps" series={steps} data={[{ date: "2026-08-10", values: { steps: 20000 } }]} />);

		const texts = ticks(container);
		expect(texts).toContain("10k");
		expect(texts.some((text) => /^\d{5,}$/.test(text ?? ""))).toBe(false);
	});
});

describe("TimeSeriesChart ranges", () => {
	const hrv: ChartSeries[] = [{ key: "ms", label: "HRV", color: 2, kind: "line" }];
	const balanced: ChartRange = { key: "balanced", label: "Balanced range", low: "lo", high: "hi", tone: "neutral" };
	const day = (date: string, ms: number | null, lo: number | null, hi: number | null): ChartPoint => ({ date, values: { ms, lo, hi } });

	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	it("draws one area per range that breaks at a day without a band and at a gap row", () => {
		const { container } = render(
			<TimeSeriesChart
				title="HRV"
				unit="ms"
				series={hrv}
				ranges={[balanced]}
				data={[
					day("2026-08-10", 50, 45, 60),
					day("2026-08-11", 52, 45, 60),
					day("2026-08-12", 51, null, null),
					day("2026-08-13", 49, 46, 61),
					day("2026-08-14", 50, 46, 61),
					day("2026-09-20", 48, 46, 61),
					day("2026-09-21", 48, 46, 61),
				]}
			/>,
		);

		const areas = container.querySelectorAll(".recharts-area-area");
		expect(areas).toHaveLength(1);
		expect(areas[0].getAttribute("fill")).toBe("var(--chart-band-neutral)");
		// Aug 10-11, Aug 13-14 and Sep 20-21: three separate shapes, never one through the missing day or the empty month.
		expect((areas[0].getAttribute("d") ?? "").match(/M/g)).toHaveLength(3);
	});

	it("fits the y axis to a band above the data", () => {
		const data = [day("2026-08-10", 50, 70, 90), day("2026-08-11", 52, 70, 90)];
		const plain = render(<TimeSeriesChart title="HRV" unit="ms" series={hrv} data={data} />);
		const topOf = (container: HTMLElement) => Math.max(...[...container.querySelectorAll("text.recharts-cartesian-axis-tick-value[orientation='left']")].map((tick) => Number(tick.textContent)));
		const without = topOf(plain.container);
		plain.unmount();
		const banded = render(<TimeSeriesChart title="HRV" unit="ms" series={hrv} ranges={[balanced]} data={data} />);

		expect(without).toBeLessThan(60);
		expect(topOf(banded.container)).toBeGreaterThanOrEqual(90);
	});

	it("names the band in the legend", () => {
		const { container } = render(<TimeSeriesChart title="HRV" unit="ms" series={hrv} ranges={[balanced]} data={[day("2026-08-10", 50, 45, 60), day("2026-08-11", 52, 45, 60)]} />);

		const names = [...container.querySelectorAll(".recharts-legend-item-text")].map((item) => item.textContent);
		expect(names).toEqual(["Balanced range", "HRV"]);
		// A band's own fill is near the surface colour: its legend text stays secondary text, never the fill.
		expect((container.querySelector(".recharts-legend-item-text span") as HTMLElement).style.color).toBe("var(--text-secondary)");
	});

	it("adds a range column to the hidden table with lo\u2013hi and a dash for a missing end", () => {
		render(<TimeSeriesChart title="HRV" unit="ms" series={hrv} ranges={[balanced]} data={[day("2026-08-10", 50, 45.2, 60), day("2026-08-11", 52, 45, null)]} />);

		const table = screen.getByRole("table", { name: "HRV" });
		expect(
			within(table)
				.getAllByRole("columnheader")
				.map((c) => c.textContent),
		).toEqual(["Date", "HRV (ms)", "Balanced range (ms)"]);
		const cells = within(table)
			.getAllByRole("row")
			.slice(1)
			.map((row) => within(row).getAllByRole("cell")[2].textContent);
		expect(cells).toEqual(["45\u201360", "\u2014"]);
	});

	it("shows the empty state when only the band has values", () => {
		render(<TimeSeriesChart title="HRV" unit="ms" series={hrv} ranges={[balanced]} data={[day("2026-08-10", null, 45, 60), day("2026-08-11", null, 45, 60)]} />);

		expect(screen.getByText("No data in this range")).toBeInTheDocument();
	});

	it("rejects a range key that a series, an end or the chart owns", () => {
		const data = [day("2026-08-10", 50, 45, 60)];
		const render1 = (range: ChartRange) => () => render(<TimeSeriesChart title="HRV" unit="ms" series={hrv} ranges={[range]} data={data} />);

		expect(render1({ ...balanced, key: "ms" })).toThrow("range key");
		expect(render1({ ...balanced, key: "lo" })).toThrow("range key");
		expect(render1({ ...balanced, key: "gap" })).toThrow("range key");
	});
});

describe("TimeSeriesChart status points and line styles", () => {
	const dots: ChartSeries[] = [{ key: "ms", label: "Overnight HRV", color: 2, kind: "point" }];
	const status = (tone: "good" | "caution" | "bad" | "neutral", label: string) => ({ ms: { tone, label } });
	const data: ChartPoint[] = [
		{ date: "2026-08-10", values: { ms: 55 }, status: status("good", "Balanced") },
		{ date: "2026-08-11", values: { ms: 48 }, status: status("caution", "Unbalanced") },
		{ date: "2026-08-12", values: { ms: 40 }, status: status("bad", "Low") },
		{ date: "2026-08-13", values: { ms: 51 }, status: status("neutral", "Unknown") },
		{ date: "2026-08-14", values: { ms: 52 } },
		{ date: "2026-08-15", values: { ms: 56 }, status: status("good", "Balanced") },
	];

	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	it("fills each dot by its status token and a point without status muted", () => {
		const { container } = render(<TimeSeriesChart title="HRV" unit="ms" series={dots} data={data} />);

		const fills = [...container.querySelectorAll(".recharts-line-dots circle")].map((dot) => dot.getAttribute("fill"));
		expect(fills).toEqual(["var(--good)", "var(--caution)", "var(--bad)", "var(--text-muted)", "var(--text-muted)", "var(--good)"]);
	});

	it("keeps the series colour for a point series without any status", () => {
		const { container } = render(<TimeSeriesChart title="HRV" unit="ms" series={dots} data={data.map(({ date, values }) => ({ date, values }))} />);

		expect(container.querySelector(".recharts-line-dots circle")?.getAttribute("fill")).toBe("var(--chart-2)");
	});

	it("lists only the labels present in the key, in tone order, each with a token dot", () => {
		render(<TimeSeriesChart title="HRV" unit="ms" series={dots} data={[data[2], data[0], data[1], data[5]]} />);

		const key = screen.getByRole("list", { name: "HRV point colours" });
		const items = within(key).getAllByRole("listitem");
		expect(items.map((item) => item.textContent)).toEqual(["Balanced", "Unbalanced", "Low"]);
		expect(items.map((item) => item.querySelector("span[aria-hidden]")?.className)).toEqual([expect.stringContaining("bg-good"), expect.stringContaining("bg-caution"), expect.stringContaining("bg-bad")]);
		expect(key.className).not.toContain("sr-only");
	});

	it("has no legend icon in a colour no dot has: the status key carries the series name and the dot colours", () => {
		const { container } = render(<TimeSeriesChart title="HRV" unit="ms" series={dots} data={data} />);

		expect(container.querySelectorAll(".recharts-legend-item")).toHaveLength(0);
		expect(within(screen.getByRole("list", { name: "HRV point colours" }).parentElement as HTMLElement).getByText("Overnight HRV")).toBeInTheDocument();
	});

	it("keeps the series colour legend icon for a point series without any status", () => {
		const { container } = render(<TimeSeriesChart title="HRV" unit="ms" series={[...dots, { key: "mean", label: "Mean", color: 1, kind: "line" }]} data={data.map(({ date, values }) => ({ date, values }))} />);

		expect(container.querySelectorAll(".recharts-legend-item")).toHaveLength(2);
	});

	it("has no key without a status and a muted dot for a neutral one", () => {
		const plain = render(<TimeSeriesChart title="HRV" unit="ms" series={dots} data={[{ date: "2026-08-10", values: { ms: 55 } }]} />);
		expect(screen.queryByRole("list", { name: "HRV point colours" })).not.toBeInTheDocument();
		plain.unmount();
		render(<TimeSeriesChart title="HRV" unit="ms" series={dots} data={[data[3]]} />);

		expect(
			within(screen.getByRole("list", { name: "HRV point colours" }))
				.getByRole("listitem")
				.querySelector("span[aria-hidden]")?.className,
		).toContain("bg-muted");
	});

	it("formats the hidden table values with the decimals of the unit, like the tooltip", () => {
		const bpm: ChartSeries[] = [{ key: "bpm", label: "Resting", color: 1, kind: "line" }];
		const kg: ChartSeries[] = [{ key: "kg", label: "Weight", color: 1, kind: "line" }];
		const cell = (container: HTMLElement) => container.querySelector("tbody tr td:nth-child(2)")?.textContent;

		const heart = render(<TimeSeriesChart title="Heart rate" unit="bpm" series={bpm} data={[{ date: "2026-08-10", values: { bpm: 55 } }]} />);
		expect(cell(heart.container)).toBe("55");
		const weight = render(<TimeSeriesChart title="Body weight" unit="kg" series={kg} data={[{ date: "2026-08-10", values: { kg: 80 } }]} />);
		expect(cell(weight.container)).toBe("80.0");
	});

	it("names the status in the hidden table cell", () => {
		render(<TimeSeriesChart title="HRV" unit="ms" series={dots} data={data} />);

		const cells = within(screen.getByRole("table", { name: "HRV" }))
			.getAllByRole("row")
			.slice(1)
			.map((row) => within(row).getAllByRole("cell")[1].textContent);
		expect(cells).toEqual(["55 (Balanced)", "48 (Unbalanced)", "40 (Low)", "51 (Unknown)", "52", "56 (Balanced)"]);
	});

	it("rejects a series key `status` that the rows own", () => {
		expect(() => render(<TimeSeriesChart title="X" unit="ms" series={[{ key: "status", label: "S", color: 1, kind: "line" }]} data={data} />)).toThrow("series key");
	});

	it("draws a dashed series with a dashed legend icon", () => {
		const { container } = render(
			<TimeSeriesChart
				title="HRV"
				unit="ms"
				series={[
					{ key: "ms", label: "Low threshold", color: 3, kind: "line", dashed: true },
					{ key: "other", label: "Other", color: 1, kind: "line" },
				]}
				data={[
					{ date: "2026-08-10", values: { ms: 40 } },
					{ date: "2026-08-11", values: { ms: 41 } },
				]}
			/>,
		);

		expect(container.querySelector(".recharts-line-curve")?.getAttribute("stroke-dasharray")).toBe("4 4");
		expect(container.querySelector(".recharts-legend-item .recharts-legend-icon")?.getAttribute("stroke-dasharray")).toBe("4 4");
	});

	it("draws a dot on every value of a sparse dotted line and none on a dense daily one", () => {
		const daily = Array.from({ length: 30 }, (_, index) => ({ date: `2026-08-${String(index + 1).padStart(2, "0")}`, values: { ms: 50 + (index % 3) } }));
		const dotsOf = (data: ChartPoint[], dotted: boolean) => {
			const { container } = render(<TimeSeriesChart title="A" unit="ms" series={[{ key: "ms", label: "A", color: 1, kind: "line", dots: dotted }]} data={data} />);
			const count = container.querySelectorAll(".recharts-line-dots circle").length;
			cleanup();
			return count;
		};

		expect(dotsOf(daily, false)).toBe(0);
		expect(dotsOf(daily, true)).toBe(0);
	});

	it("draws dots on a series with values on fewer than half of its days, none on exactly half", () => {
		const dotsOf = (days: number[], dotted: boolean) => {
			const data = days.map((day) => ({ date: `2026-08-${String(day).padStart(2, "0")}`, values: { ms: 50 + day } }));
			const { container } = render(<TimeSeriesChart title="A" unit="ms" series={[{ key: "ms", label: "A", color: 1, kind: "line", dots: dotted }]} data={data} />);
			const count = container.querySelectorAll(".recharts-line-dots circle").length;
			cleanup();
			return count;
		};

		// Days 1 and 2 are joined by the line and get a dot only from `dots`; day 7 is lone and always has one.
		expect(dotsOf([1, 2, 7], false)).toBe(1);
		expect(dotsOf([1, 2, 7], true)).toBe(3);
		expect(dotsOf([1, 2, 6], true)).toBe(1);
	});

	it("gives a line an active dot of r 3 in its colour", async () => {
		const { container } = render(
			<TimeSeriesChart
				title="A"
				unit="ms"
				series={[{ key: "ms", label: "A", color: 4, kind: "line" }]}
				data={[
					{ date: "2026-08-10", values: { ms: 50 } },
					{ date: "2026-08-11", values: { ms: 52 } },
				]}
			/>,
		);

		const box = { x: 0, y: 0, left: 0, top: 0, right: 640, bottom: 240, width: 640, height: 240, toJSON: () => ({}) };
		const rect = vi.spyOn(Element.prototype, "getBoundingClientRect").mockReturnValue(box);
		fireEvent.mouseMove(container.querySelector(".recharts-wrapper") as Element, { clientX: 300, clientY: 100 });
		await waitFor(() => expect(container.querySelector(".recharts-active-dot circle")).not.toBeNull());
		const active = container.querySelector(".recharts-active-dot circle");
		expect(active?.getAttribute("r")).toBe("3");
		expect(active?.getAttribute("fill")).toBe("var(--chart-4)");
		rect.mockRestore();
	});
});

describe("TimeSeriesChart connected, thin, stacked and sized series", () => {
	const readingDays = ["2026-08-10", "2026-08-20", "2026-08-30"];
	const rows = readingDays.map((date, index) => ({ date, values: { kg: 80 + index } }));
	const single = (extra: Partial<ChartSeries>): ChartSeries[] => [{ key: "kg", label: "Weight", color: 1, kind: "line", ...extra }];

	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	it("bridges days without a value with one path when the line connects", () => {
		const open = render(<TimeSeriesChart title="W" unit="kg" series={single({})} data={rows} />);
		const apart = (open.container.querySelector(".recharts-line-curve")?.getAttribute("d") ?? "").match(/M/g)?.length;
		open.unmount();
		const joined = render(<TimeSeriesChart title="W" unit="kg" series={single({ connect: true })} data={rows} />);

		expect(apart).toBe(3);
		expect((joined.container.querySelector(".recharts-line-curve")?.getAttribute("d") ?? "").match(/M/g)).toHaveLength(1);
	});

	it("draws no dot between gap rows of a connected line without dots, and one per value with dots", () => {
		const plain = render(<TimeSeriesChart title="W" unit="kg" series={single({ connect: true })} data={rows} />);
		const without = plain.container.querySelectorAll(".recharts-line-dots circle").length;
		plain.unmount();
		const dotted = render(<TimeSeriesChart title="W" unit="kg" series={single({ connect: true, dots: true })} data={rows} />);

		expect(without).toBe(0);
		expect(dotted.container.querySelectorAll(".recharts-line-dots circle")).toHaveLength(3);
	});

	it("draws no dot on a connected line for two readings of one day between other days", () => {
		const twice = [rows[0], { date: "2026-08-20", values: { kg: 81 } }, { date: "2026-08-20", values: { kg: 81.5 } }, rows[2]];
		const { container } = render(<TimeSeriesChart title="W" unit="kg" series={single({ connect: true })} data={twice} />);

		expect(container.querySelectorAll(".recharts-line-dots circle")).toHaveLength(0);
	});

	it("keeps the dot of a lone connected reading", () => {
		const { container } = render(<TimeSeriesChart title="W" unit="kg" series={single({ connect: true })} data={[rows[0]]} />);

		expect(container.querySelectorAll(".recharts-line-dots circle")).toHaveLength(1);
	});

	it("draws a thin line 1 px wide and a plain one 2 px", () => {
		const thin = render(<TimeSeriesChart title="W" unit="kg" series={single({ thin: true })} data={rows} />);
		const thinWidth = thin.container.querySelector(".recharts-line-curve")?.getAttribute("stroke-width");
		thin.unmount();
		const plain = render(<TimeSeriesChart title="W" unit="kg" series={single({})} data={rows} />);

		expect(thinWidth).toBe("1");
		expect(plain.container.querySelector(".recharts-line-curve")?.getAttribute("stroke-width")).toBe("2");
	});

	it("stacks two bars of one stack so the upper one ends at the lower one's top", () => {
		const stacked: ChartSeries[] = [
			{ key: "fat", label: "Fat mass", color: 5, kind: "bar", stack: "mass" },
			{ key: "lean", label: "Fat-free mass", color: 4, kind: "bar", stack: "mass" },
		];
		const { container } = render(<TimeSeriesChart title="Mass" unit="kg" series={stacked} data={[{ date: "2026-08-10", values: { fat: 16, lean: 64 } }]} />);

		const bars = [...container.querySelectorAll(".recharts-bar")].map((bar) => bar.querySelector(".recharts-bar-rectangle path, .recharts-bar-rectangle rect"));
		const [fat, lean] = bars.map((bar) => ({ y: Number(bar?.getAttribute("y")), height: Number(bar?.getAttribute("height")) }));
		expect(bars).toHaveLength(2);
		expect(lean.y + lean.height).toBeCloseTo(fat.y, 3);
		expect(fat.height).toBeGreaterThan(0);
	});

	it("keeps a stacked bar at least 6 px wide over a long range", () => {
		const stacked: ChartSeries[] = [{ key: "a", label: "A", color: 5, kind: "bar", stack: "s" }];
		const days = Array.from({ length: 12 }, (_, index) => ({ date: `2026-0${1 + index}-15`.replace("2026-010", "2026-10").replace("2026-011", "2026-11").replace("2026-012", "2026-12"), values: { a: 60 } }));
		const { container } = render(<TimeSeriesChart title="Long" unit="kg" series={stacked} data={days} />);

		const widths = [...container.querySelectorAll(".recharts-bar-rectangle rect")].map((bar) => Number(bar.getAttribute("width")));
		expect(widths).toHaveLength(12);
		expect(Math.min(...widths)).toBeGreaterThanOrEqual(6);
	});

	it("sets the height of the chart and of its empty state", () => {
		const full = render(<TimeSeriesChart title="W" unit="kg" series={single({})} data={rows} height={160} />);
		const wrapper = full.container.querySelector(".recharts-wrapper")?.getAttribute("height");
		full.unmount();
		const empty = render(<TimeSeriesChart title="W" unit="kg" series={single({})} data={[]} height={160} />);

		expect(wrapper).toBe("160");
		expect(empty.container.querySelector("p")?.getAttribute("style")).toContain("height: 160px");
	});

	it("sizes the y axis for the sum of a stack", () => {
		const stacked: ChartSeries[] = [
			{ key: "a", label: "A", color: 5, kind: "bar", stack: "s" },
			{ key: "b", label: "B", color: 4, kind: "bar", stack: "s" },
		];
		const { container } = render(<TimeSeriesChart title="Sum" unit="kg" series={stacked} data={[{ date: "2026-08-10", values: { a: 60, b: 50 } }]} />);

		// 60 alone gives "60.0" and the round-up digit, 46 px; the stack reaches 110, one more digit, 53 px.
		expect(container.querySelector("text.recharts-cartesian-axis-tick-value[orientation='left']")?.getAttribute("width")).toBe("53");
	});
});

describe("TimeSeriesChart markers", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	const mixed: ChartSeries[] = [
		{ key: "km", label: "Distance", color: 1, kind: "bar" },
		{ key: "pace", label: "Pace", color: 2, kind: "line" },
	];
	const days: ChartPoint[] = [
		{ date: "2026-08-10", values: { km: 3, pace: 2 } },
		{ date: "2026-08-11", values: { km: 4, pace: 3 } },
		{ date: "2026-08-12", values: { km: 5, pace: 1 } },
	];
	const markers: ChartMarkers = {
		name: "Tagged day",
		days: [
			{ date: "2026-08-11", label: "Illness, Fast" },
			{ date: "2026-09-01", label: "Race" },
		],
	};

	it("draws a dashed muted vertical line per marked day of the data, behind the bars and lines", async () => {
		const { container } = render(<TimeSeriesChart title="Training" unit="km" series={mixed} data={days} markers={markers} />);

		await waitFor(() => expect(container.querySelector(".chart-marker .recharts-reference-line-line")).not.toBeNull());
		const marker = container.querySelector(".chart-marker")!;
		const line = marker.querySelector(".recharts-reference-line-line")!;
		expect(container.querySelectorAll(".chart-marker")).toHaveLength(1);
		expect(line.getAttribute("stroke")).toBe("var(--text-muted)");
		expect(line.getAttribute("stroke-dasharray")).toBe("2 3");
		expect(line.getAttribute("x1")).toBe(line.getAttribute("x2"));
		expect(marker.compareDocumentPosition(container.querySelector(".recharts-bar")!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
		expect(marker.compareDocumentPosition(container.querySelector(".recharts-line")!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
	});

	it("titles each marker line with the day and its tags, the title first so the native tooltip fires", async () => {
		const { container } = render(<TimeSeriesChart title="Training" unit="km" series={mixed} data={days} markers={markers} />);

		await waitFor(() => expect(container.querySelector(".chart-marker .recharts-reference-line-line title")).not.toBeNull());
		const line = container.querySelector(".chart-marker .recharts-reference-line-line")!;
		const title = line.querySelector("title")!;
		expect(line.firstElementChild).toBe(title);
		expect(title.textContent).toBe("Tue, Aug 11: Illness, Fast");
	});

	it("lists the hovered tagged day's tags in the chart tooltip", async () => {
		const { container } = render(<TimeSeriesChart title="Training" unit="km" series={mixed} data={days} markers={markers} />);

		const box = { x: 0, y: 0, left: 0, top: 0, right: 640, bottom: 240, width: 640, height: 240, toJSON: () => ({}) };
		const rect = vi.spyOn(Element.prototype, "getBoundingClientRect").mockReturnValue(box);
		fireEvent.mouseMove(container.querySelector(".recharts-wrapper") as Element, { clientX: 330, clientY: 100 });
		await waitFor(() => expect(screen.queryByText("Tags: Illness, Fast")).not.toBeNull());
		rect.mockRestore();
	});

	it("centres the marker key like the legend", () => {
		render(<TimeSeriesChart title="Training" unit="km" series={mixed} data={days} markers={markers} />);

		expect(screen.getByText("Tagged day")).toHaveClass("justify-center");
	});

	it("names the markers in a key under the plot and lists the marked days of the data for the screen reader", () => {
		const { container } = render(<TimeSeriesChart title="Distance" unit="km" series={series} data={data} markers={markers} />);

		const key = screen.getByText("Tagged day");
		expect(key.querySelector("span")).toHaveClass("border-dashed", "border-muted");
		expect(key.querySelector("span")).toHaveAttribute("aria-hidden", "true");
		expect(container.querySelector(".recharts-legend-wrapper")).toBeNull();
		const list = screen.getByRole("list", { name: "Distance markers" });
		expect(list).toHaveClass("sr-only");
		expect([...list.querySelectorAll("li")].map((item) => item.textContent)).toEqual(["Tue, Aug 11: Illness, Fast"]);
	});

	// passes-at-base: pins the clipping — a marked day outside the data and an empty chart draw no key and no list
	it("draws no key or list without a marked day inside the data, nor on an empty chart", () => {
		render(<TimeSeriesChart title="Distance" unit="km" series={series} data={data} markers={{ name: "Tagged day", days: [{ date: "2026-09-01", label: "Race" }] }} />);

		expect(screen.queryByText("Tagged day")).not.toBeInTheDocument();
		expect(screen.queryByRole("list", { name: "Distance markers" })).not.toBeInTheDocument();

		cleanup();
		render(<TimeSeriesChart title="Distance" unit="km" series={series} data={[{ date: "2026-08-11", values: { km: null } }]} markers={markers} />);

		expect(screen.getByText("No data in this range")).toBeInTheDocument();
		expect(screen.queryByText("Tagged day")).not.toBeInTheDocument();
		expect(screen.queryByRole("list", { name: "Distance markers" })).not.toBeInTheDocument();
	});
});

describe("TimeSeriesChart muted points and opt-in headline", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	const bpm: ChartSeries[] = [{ key: "hr", label: "Max HR", color: 5, kind: "point" }];
	const days: ChartPoint[] = [
		{ date: "2026-08-10", values: { hr: 46 } },
		{ date: "2026-08-11", values: { hr: 44 } },
		{ date: "2026-08-12", values: { hr: 43 } },
	];
	const header = (container: HTMLElement) => container.querySelector("figcaption")?.textContent;

	it("draws a muted point series's dots at 0.4 opacity, with a full-colour legend swatch", () => {
		const muted: ChartSeries[] = [
			{ ...bpm[0], muted: true },
			{ key: "peak", label: "7-day peak", color: 5, kind: "line" },
		];
		const { container } = render(<TimeSeriesChart title="Maximum heart rate" unit="bpm" series={muted} data={days} />);

		const dots = [...container.querySelectorAll(".recharts-line-dots circle")];
		expect(dots).toHaveLength(3);
		expect(dots.every((dot) => dot.getAttribute("fill-opacity") === "0.4")).toBe(true);
		expect([...container.querySelectorAll(".recharts-legend-item-text")].map((item) => item.textContent)).toEqual(expect.arrayContaining(["Max HR", "7-day peak"]));
		expect(container.querySelectorAll(".recharts-legend-item-text")).toHaveLength(2);
		expect(container.querySelector(".recharts-legend-item .recharts-symbols")?.getAttribute("fill-opacity")).not.toBe("0.4");
	});

	it("leaves points from headlineBefore out of the headline while drawing them and listing them in the table", () => {
		const { container } = render(<TimeSeriesChart title="Maximum heart rate" unit="bpm" series={bpm} data={days} headlineBefore="2026-08-12" />);

		expect(header(container)).toBe("Maximum heart rate44 bpm · avg 45.0");
		expect(container.querySelectorAll(".recharts-line-dots circle")).toHaveLength(3);
		const table = within(screen.getByRole("table", { name: "Maximum heart rate" }));
		expect(table.getAllByRole("row")).toHaveLength(4);
		expect(table.getByText("43")).toBeInTheDocument();
	});

	it("has no headline value when headlineBefore leaves no complete day", () => {
		const { container } = render(<TimeSeriesChart title="Maximum heart rate" unit="bpm" series={bpm} data={days.slice(0, 1)} headlineBefore="2026-08-10" />);

		expect(header(container)).toBe("Maximum heart rate");
		expect(container.querySelectorAll(".recharts-line-dots circle")).toHaveLength(1);
	});

	it("formats the average with headlineAvgDecimals instead of the one-decimal floor", () => {
		const whole = render(<TimeSeriesChart title="Maximum heart rate" unit="bpm" series={bpm} data={days} headlineAvgDecimals={0} />);
		const floored = render(<TimeSeriesChart title="Maximum heart rate" unit="bpm" series={bpm} data={days} />);

		expect(header(whole.container)).toBe("Maximum heart rate43 bpm · avg 44");
		expect(header(floored.container)).toBe("Maximum heart rate43 bpm · avg 44.3");
	});
});
