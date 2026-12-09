import type { WeeklyRollupDto } from "../api/types";
import type { ChartPoint, ChartSeries } from "../components/charts/types";

export interface WeeklyChartSpec {
	readonly title: string;
	/** The one unit of the y axis; every series of the chart is in it. */
	readonly unit: string;
	readonly series: readonly ChartSeries[];
	readonly data: readonly ChartPoint[];
}

/** The weekly trend charts, one unit each (no dual axes): running distance in km, overnight HRV in ms. */
export function weeklyCharts(weeks: readonly WeeklyRollupDto[]): WeeklyChartSpec[] {
	return [
		{
			title: "Training",
			unit: "km",
			series: [{ key: "runDistanceKm", label: "Run distance", color: 1, kind: "bar" }],
			data: weeks.map((w) => ({ date: w.weekStart, values: { runDistanceKm: w.training.runDistanceKm } })),
		},
		{
			title: "Recovery",
			unit: "ms",
			series: [{ key: "hrvLastNightMs", label: "Overnight HRV", color: 2, kind: "line" }],
			data: weeks.map((w) => ({ date: w.weekStart, values: { hrvLastNightMs: w.wellness.hrvLastNightMs } })),
		},
	];
}
