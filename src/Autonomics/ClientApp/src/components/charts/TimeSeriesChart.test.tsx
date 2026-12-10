import { render, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { TimeSeriesChart } from "./TimeSeriesChart";
import type { ChartPoint, ChartSeries } from "./types";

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

	it("renders the series name in the legend", () => {
		render(<TimeSeriesChart title="Training" unit="km" series={series} data={data} />);

		expect(screen.getByText("Distance")).toBeInTheDocument();
	});

	it("gives the screen reader a table with a dash for a missing value and a real zero", () => {
		render(<TimeSeriesChart title="Training" unit="km" series={series} data={data} />);

		const table = screen.getByRole("table", { name: "Training" });
		expect(table.closest(".sr-only")).not.toBeNull();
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

	it("names each band in the sr-only summary, clipped to the dates of the data", () => {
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
		).toEqual(["Improvement: Aug 10–17", "Decline: Aug 24"]);
		expect([...container.querySelectorAll(".recharts-reference-area-rect")].map((rect) => rect.getAttribute("fill"))).toEqual(["var(--good-subtle)", "var(--bad-subtle)"]);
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
});
