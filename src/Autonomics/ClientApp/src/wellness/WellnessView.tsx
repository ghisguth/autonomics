import { useState } from "react";
import { describeError } from "../api/client";
import type { DailyWellnessDto, DayTagsDto, Vo2PhaseDto, Vo2TrendDto, WellnessResponse } from "../api/types";
import { DailyTable, type DailyTableColumn } from "../components/DailyTable";
import { FamilyTabs } from "../components/FamilyTabs";
import { TimeSeriesChart } from "../components/charts/TimeSeriesChart";
import type { ChartMarkers, ChartPoint } from "../components/charts/types";
import { StatusChip } from "../components/StatusChip";
import { Value } from "../components/Value";
import { dayTagList } from "../format/labels";
import { formatDecimal, formatSigned, plural } from "../format/number";
import { formatLocalDay } from "../format/time";
import { addDays } from "../dateRange/range";
import { LoadFocusBars } from "./LoadFocusBars";
import { phaseBands, phaseLabel, phaseTone } from "./phaseBands";
import { familyFor, wellnessFamilies, type WellnessChartSpec, type WellnessFamily, type WellnessKey, type WellnessSeries } from "./wellnessFamilies";

const tabs = wellnessFamilies.map((family) => ({ id: family.id, label: family.label }));

function chartPoints(spec: WellnessChartSpec, days: readonly DailyWellnessDto[]): ChartPoint[] {
	const means = new Map<string, Map<string, number | null>>();
	const peaks = new Map<string, Map<string, number | null>>();
	return days.map((day) => {
		const status = Object.fromEntries(
			spec.series.flatMap((s) => {
				const text = s.status === undefined ? null : day[s.status.source];
				return s.status === undefined || typeof text !== "string" ? [] : [[s.key, { tone: s.status.tone(text), label: s.status.label(text) }]];
			}),
		);
		return {
			date: day.date,
			values: {
				...Object.fromEntries((spec.ranges ?? []).flatMap((r) => [r.low, r.high]).map((key) => [key, numberOf(day, key)])),
				...Object.fromEntries(
					spec.series.map((s) => [
						s.key,
						s.trailingMean !== undefined ? (meanOf(means, days, s).get(day.date) ?? null) : s.trailingMax !== undefined ? (maxOf(peaks, days, s).get(day.date) ?? null) : numberOf(day, s.source, s.divisor),
					]),
				),
			},
			status: Object.keys(status).length === 0 ? undefined : status,
		};
	});
}

/** The fewest readings in the window for a trailing mean or peak to be drawn. */
const MIN_MEAN_READINGS = 4;

/** The trailing means of `s` for every day, computed once per `chartPoints` call; series sharing source, divisor and window share one pass. */
function meanOf(cache: Map<string, Map<string, number | null>>, days: readonly DailyWellnessDto[], s: WellnessSeries): Map<string, number | null> {
	const key = `${s.source}|${s.divisor ?? 1}|${s.trailingMean}`;
	let byDate = cache.get(key);
	if (byDate === undefined) {
		byDate = trailingMeans(days, s);
		cache.set(key, byDate);
	}

	return byDate;
}

/** The trailing peaks of `s` for every day, computed once per `chartPoints` call; series sharing source, divisor and window share one pass. */
function maxOf(cache: Map<string, Map<string, number | null>>, days: readonly DailyWellnessDto[], s: WellnessSeries): Map<string, number | null> {
	const key = `${s.source}|${s.divisor ?? 1}|${s.trailingMax}`;
	let byDate = cache.get(key);
	if (byDate === undefined) {
		byDate = trailingMaxes(days, s);
		cache.set(key, byDate);
	}

	return byDate;
}

/**
 * The mean of the series' column over each day's calendar window `addDays(date, 1 - window)` to `date` (both ends in), in one O(N) pass:
 * `days` are the API's rows, oldest first; days without a value are skipped, not counted as zero; `null` with fewer than `MIN_MEAN_READINGS` values in the window.
 */
function trailingMeans(days: readonly DailyWellnessDto[], s: WellnessSeries): Map<string, number | null> {
	const window = s.trailingMean ?? 1;
	const dates: string[] = [];
	const values: number[] = [];
	for (const day of days) {
		const value = numberOf(day, s.source, s.divisor);
		if (value !== null) {
			dates.push(day.date);
			values.push(value);
		}
	}

	const byDate = new Map<string, number | null>();
	let left = 0;
	let next = 0;
	let sum = 0;
	for (const day of days) {
		const from = addDays(day.date, 1 - window);
		while (next < dates.length && dates[next] <= day.date) {
			sum += values[next];
			next++;
		}

		while (left < next && dates[left] < from) {
			sum -= values[left];
			left++;
		}

		const count = next - left;
		byDate.set(day.date, count < MIN_MEAN_READINGS ? null : sum / count);
	}

	return byDate;
}

/**
 * The peak of the series' column over each day's calendar window `addDays(date, 1 - window)` to `date` (both ends in), in one O(N) pass with a monotonic
 * decreasing deque; the reading count in the window is its own two-pointer count, so a rising week counts as its readings and not as the deque's one entry;
 * `null` with fewer than `MIN_MEAN_READINGS` values in the window.
 */
function trailingMaxes(days: readonly DailyWellnessDto[], s: WellnessSeries): Map<string, number | null> {
	const window = s.trailingMax ?? 1;
	const dates: string[] = [];
	const values: number[] = [];
	for (const day of days) {
		const value = numberOf(day, s.source, s.divisor);
		if (value !== null) {
			dates.push(day.date);
			values.push(value);
		}
	}

	const byDate = new Map<string, number | null>();
	const deque: number[] = [];
	let left = 0;
	let next = 0;
	for (const day of days) {
		const from = addDays(day.date, 1 - window);
		while (next < dates.length && dates[next] <= day.date) {
			while (deque.length > 0 && values[deque[deque.length - 1]] <= values[next]) {
				deque.pop();
			}

			deque.push(next);
			next++;
		}

		while (left < next && dates[left] < from) {
			if (deque[0] === left) {
				deque.shift();
			}

			left++;
		}

		const count = next - left;
		byDate.set(day.date, count < MIN_MEAN_READINGS ? null : values[deque[0]]);
	}

	return byDate;
}

function numberOf(day: DailyWellnessDto, key: WellnessKey, divisor = 1): number | null {
	const value = day[key];
	return typeof value === "number" ? value / divisor : null;
}

function dayColumns(family: WellnessFamily): DailyTableColumn<DailyWellnessDto>[] {
	return [
		{ key: "date", header: "Date", render: (day) => formatLocalDay(day.date) },
		...family.columns.map((column) => ({
			key: column.key,
			header: column.header,
			unit: column.unit,
			value: (day: DailyWellnessDto) => day[column.key],
			numeric: column.text !== true,
			render: (day: DailyWellnessDto) => {
				const value = day[column.key];
				if (value === null) {
					return <Value value={null} format={column.format} />;
				}
				if (column.tone !== undefined) {
					return <StatusChip tone={column.tone(value)}>{column.format(value)}</StatusChip>;
				}
				return typeof value === "string" ? column.format(value) : <Value value={value} format={column.format} />;
			},
		})),
	];
}

const phaseToneClass = { good: "text-good", bad: "text-bad", neutral: "text-muted" } as const;

const phaseColumns: DailyTableColumn<Vo2PhaseDto>[] = [
	{ key: "kind", header: "Phase", render: (phase) => <span className={phaseToneClass[phaseTone(phase.kind)]}>{phaseLabel(phase.kind)}</span> },
	{ key: "start", header: "Start", render: (phase) => formatLocalDay(phase.start) },
	{ key: "end", header: "End", render: (phase) => formatLocalDay(phase.end) },
	{ key: "days", header: "Days", numeric: true, render: (phase) => phase.days },
	{ key: "startMean", header: "Start VO2", unit: "ml/kg/min", numeric: true, render: (phase) => formatDecimal(phase.startMean) },
	{ key: "endMean", header: "End VO2", unit: "ml/kg/min", numeric: true, render: (phase) => formatDecimal(phase.endMean) },
	{ key: "change", header: "Change", unit: "ml/kg/min", numeric: true, render: (phase) => formatSigned(phase.change) },
	{ key: "loadAerobicHighAvg", header: "Aer high", unit: "load", numeric: true, render: (phase) => <Value value={phase.loadAerobicHighAvg} format={(v) => formatDecimal(v)} /> },
	{ key: "loadAerobicLowAvg", header: "Aer low", unit: "load", numeric: true, render: (phase) => <Value value={phase.loadAerobicLowAvg} format={(v) => formatDecimal(v)} /> },
	{ key: "stressAvg", header: "Stress", unit: "score", numeric: true, render: (phase) => <Value value={phase.stressAvg} format={(v) => formatDecimal(v)} /> },
	{ key: "hrvLastNightMsAvg", header: "HRV", unit: "ms", numeric: true, render: (phase) => <Value value={phase.hrvLastNightMsAvg} format={(v) => formatDecimal(v)} /> },
];

function Vo2Section({ trend, markers }: { trend: Vo2TrendDto | null; markers: ChartMarkers }) {
	const points: ChartPoint[] = (trend?.days ?? []).map((day) => ({ date: day.date, values: { vo2Max: day.vo2Max, rollingMean: day.rollingMean } }));
	return (
		<>
			<TimeSeriesChart
				title="VO2 max"
				unit="ml/kg/min"
				series={[
					{ key: "vo2Max", label: "Measured", color: 2, kind: "point" },
					{ key: "rollingMean", label: "Rolling mean", color: 1, kind: "line" },
				]}
				data={points}
				bands={phaseBands(trend?.phases ?? [])}
				markers={markers}
			/>
			{trend !== null &&
				(trend.phases.length === 0 ? (
					<p className="text-muted text-sm">No VO2 phases overlap this range</p>
				) : (
					<DailyTable label="VO2 phases" columns={phaseColumns} rows={trend.phases} rowKey={(phase) => `${phase.kind}-${phase.start}`} />
				))}
		</>
	);
}

interface WellnessViewProps {
	/** The family id from the URL; an unknown one shows the first family. */
	family: string;
	onFamilyChange: (id: string) => void;
	/** The response, or `undefined` while the family loads or failed (see `error`). */
	data: WellnessResponse | undefined;
	/** Why the family could not be read, or `null`. */
	error?: unknown;
	/** The settings' short sleep threshold in hours, or `null` / `undefined` when it is not known: the Sleep duration chart then has no line. */
	shortSleepHours?: number | null;
	/** The tagged days of the range, drawn as markers on every chart; none while they load or when their read failed. */
	dayTags?: readonly DayTagsDto[];
	/** The user's local today (`YYYY-MM-DD`): a `completeDaysOnly` chart's headline ends at the day before it. */
	today?: string;
}

/** The family tabs (always mounted, so focus survives a family change), then the charts of the chosen family and its daily table, or the loading or error state. */
export function WellnessView({ family: familyId, onFamilyChange, data, error = null, shortSleepHours = null, dayTags = [], today }: WellnessViewProps) {
	const [onlyWithData, setOnlyWithData] = useState(true);
	const family = familyFor(familyId);
	const hasValue = (value: unknown) => value !== null && !(family.zeroIsEmpty === true && value === 0);
	const withData = data === undefined ? [] : data.days.filter((day) => family.columns.some((column) => hasValue(day[column.key])));
	const hiddenCount = data === undefined ? 0 : data.days.length - withData.length;
	const rows = data === undefined ? [] : onlyWithData ? withData : data.days;
	const markers: ChartMarkers = { name: "Tagged day", days: dayTags.map((day) => ({ date: day.date, label: dayTagList(day.tags) })) };

	return (
		<div className="flex flex-col gap-4">
			<FamilyTabs label="Wellness family" tabs={tabs} value={family.id} onChange={onFamilyChange} />
			{data === undefined ? (
				error ? (
					<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
						Wellness unavailable: {describeError(error)}
					</p>
				) : (
					<p className="text-muted text-sm">Loading the wellness data…</p>
				)
			) : (
				<WellnessBody family={family} data={data} rows={rows} shortSleepHours={shortSleepHours} markers={markers} hiddenCount={hiddenCount} onlyWithData={onlyWithData} onOnlyWithDataChange={setOnlyWithData} today={today} />
			)}
		</div>
	);
}

function hasData(chart: WellnessChartSpec, days: readonly DailyWellnessDto[]): boolean {
	return chart.series.some((s) => days.some((day) => numberOf(day, s.source) !== null));
}

/** The charts without a series whose values are all 0 or missing (`hideWhenZero`), split into those with a value in the range and the empty ones; when none has a value every chart is drawn. */
function visibleCharts(family: WellnessFamily, days: readonly DailyWellnessDto[]): { shown: WellnessChartSpec[]; empty: WellnessChartSpec[] } {
	const trimmed = family.charts.map((chart) => ({ ...chart, series: chart.series.filter((s) => s.hideWhenZero !== true || days.some((day) => (numberOf(day, s.source) ?? 0) !== 0)) }));
	const shown = trimmed.filter((chart) => hasData(chart, days));
	return shown.length === 0 ? { shown: [...family.charts], empty: [] } : { shown, empty: trimmed.filter((chart) => !shown.includes(chart)) };
}

interface WellnessBodyProps {
	family: WellnessFamily;
	data: WellnessResponse;
	rows: readonly DailyWellnessDto[];
	shortSleepHours: number | null;
	markers: ChartMarkers;
	/** The days without a value in this family: the checkbox only exists when there are some. */
	hiddenCount: number;
	onlyWithData: boolean;
	onOnlyWithDataChange: (value: boolean) => void;
	/** The user's local today, forwarded to a `completeDaysOnly` chart as its `headlineBefore`. */
	today?: string;
}

function WellnessBody({ family, data, rows, shortSleepHours, markers, hiddenCount, onlyWithData, onOnlyWithDataChange, today }: WellnessBodyProps) {
	const caption = family.caption?.(data.days) ?? null;
	const { shown, empty } = visibleCharts(family, data.days);
	const lastNarrow = shown.map((chart) => chart.wide === true).lastIndexOf(false);
	const odd = shown.filter((chart) => chart.wide !== true).length % 2 === 1;
	return (
		<>
			{(caption !== null || family.id === "load") && (
				<div className="flex flex-wrap items-center gap-3">
					{caption !== null && <p className="text-secondary text-sm">{caption}</p>}
					{family.id === "load" && <LoadFocusBars days={data.days} />}
				</div>
			)}
			{family.id === "vo2" && <Vo2Section trend={data.vo2Trend} markers={markers} />}
			<div className="grid gap-4 lg:grid-cols-2">
				{shown.map((chart, index) => (
					<div key={chart.title} className={chart.wide === true || (odd && index === lastNarrow) ? "lg:col-span-2" : undefined}>
						<TimeSeriesChart
							title={chart.title}
							unit={chart.unit}
							series={chart.series}
							ranges={chart.ranges}
							references={chart.references?.({ shortSleepHours })}
							note={chart.note?.(data.days) ?? undefined}
							data={chartPoints(chart, data.days)}
							markers={markers}
							headlineBefore={today !== undefined && chart.completeDaysOnly === true ? today : undefined}
							headlineAvgDecimals={chart.headlineAvgDecimals}
						/>
					</div>
				))}
			</div>
			{empty.length > 0 && <p className="text-muted text-sm">No data in this range: {empty.map((chart) => chart.title).join(", ")}</p>}
			{hiddenCount > 0 && (
				<label className="flex h-11 items-center gap-2 text-sm">
					<input type="checkbox" className="accent-[var(--brand)]" checked={onlyWithData} onChange={(event) => onOnlyWithDataChange(event.target.checked)} />
					Hide {plural(hiddenCount, "day", "days")} without data
				</label>
			)}
			<DailyTable label="Daily wellness" columns={dayColumns(family)} rows={rows} rowKey={(day) => day.date} />
		</>
	);
}
