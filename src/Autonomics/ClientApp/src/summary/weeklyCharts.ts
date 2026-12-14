import type { WeeklyRollupDto } from "../api/types";
import { formatDayRange } from "../format/time";
import type { ChartPoint, ChartSeries } from "../components/charts/types";

export interface WeeklyChartSpec {
	readonly title: string;
	/** The one unit of the y axis; every series of the chart is in it. */
	readonly unit: string;
	/** A muted note after the header value. */
	readonly note?: string;
	readonly series: readonly ChartSeries[];
	readonly data: readonly ChartPoint[];
	/** Days between consecutive points: one week. */
	readonly stepDays: number;
}

/** The label of a week that covers fewer than seven days, `clipped Aug 14–16 · 3d`; shared by the table and the charts. */
export function clippedLabel(week: WeeklyRollupDto): string {
	return `clipped ${formatDayRange(week.from, week.to)} · ${week.days}d`;
}

/** A week the API returned with nothing in it (M6.18): no day with data, no session and no body reading; shared by the table and the review strip. */
export function isEmpty(week: WeeklyRollupDto): boolean {
	const t = week.training;
	const hasBody = Object.values(week.body).some((value) => value !== null);
	return week.daysWithData === 0 && t.runSessions === 0 && t.strengthSessions === 0 && t.swimSessions === 0 && !hasBody;
}

function point(w: WeeklyRollupDto, values: ChartPoint["values"]): ChartPoint {
	return w.days < 7 ? { date: w.weekStart, values, partial: clippedLabel(w) } : { date: w.weekStart, values };
}

/** The weekly trend charts, one unit each (no dual axes): weekly training load, overnight HRV in ms. Run km lives in the rollups table and the review strip, so a strength-heavy week still shows its load. */
export function weeklyCharts(weeks: readonly WeeklyRollupDto[]): WeeklyChartSpec[] {
	return [
		{
			title: "Training",
			unit: "load",
			...(weeks.some((w) => w.days < 7) ? { note: "Faded bars are partial weeks" } : {}),
			series: [{ key: "totalLoad", label: "Total load", color: 1, kind: "bar" }],
			data: weeks.map((w) => point(w, { totalLoad: w.training.totalLoad })),
			stepDays: 7,
		},
		{
			title: "Recovery",
			unit: "ms",
			series: [{ key: "hrvLastNightMs", label: "Overnight HRV", color: 2, kind: "line" }],
			data: weeks.map((w) => point(w, { hrvLastNightMs: w.wellness.hrvLastNightMs })),
			stepDays: 7,
		},
	];
}
