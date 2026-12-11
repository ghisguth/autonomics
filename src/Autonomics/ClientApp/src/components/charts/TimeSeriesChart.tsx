import type { Key, ReactElement } from "react";
import { Area, Bar, CartesianGrid, Cell, ComposedChart, Legend, Line, ReferenceArea, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { formatDecimal } from "../../format/number";
import { formatDayRange, formatLocalDay, formatShortDay } from "../../format/time";
import { dayNumber, dayString } from "./calendar";
import { ChartTooltip } from "./ChartTooltip";
import type { ChartBand, ChartPoint, ChartRange, ChartSeries } from "./types";
import { yScale, type YScale } from "./yDomain";

const HEIGHT = 240;
const initialDimension = { width: 640, height: HEIGHT };
const axisTick = { fill: "var(--text-muted)", fontSize: 12 };
const dotRadius = 3;
const labelWidth = 20;
const tickCharWidth = 7.5;
/** `offset` centres the rotated 12 px label 10 px in; the default 5 put its box 2.5 px outside the SVG, cropped. */
const axisLabel = { angle: -90, position: "insideLeft", offset: 10, fill: "var(--text-muted)", fontSize: 12, style: { textAnchor: "middle" } } as const;
const noData = "No data in this range";

interface TimeSeriesChartProps {
	title: string;
	/** The one unit of the y axis, `km`, `ms`; every series shares it. */
	unit: string;
	series: readonly ChartSeries[];
	data: readonly ChartPoint[];
	/** Shaded spans, clipped to the first and last date of `data`; one outside the data is left out. */
	bands?: readonly ChartBand[];
	/** Per-day bands between two value keys (Garmin's target, optimal and balanced ranges), drawn behind the series, named in the legend, tooltip and table; a day missing an end has no band. */
	ranges?: readonly ChartRange[];
	/** Calendar days between consecutive readings of a regular series (7 for weekly); readings further apart break the line. Default 1. */
	stepDays?: number;
}

const bandFill = { good: "var(--good-subtle)", bad: "var(--bad-subtle)", neutral: "var(--surface-muted)" } as const;

/** The band clipped to the first and last day of the data; `null` when none of it is left. Dates are `YYYY-MM-DD`, so they compare as text. */
function clipBand(band: ChartBand, data: readonly ChartPoint[]): ChartBand | null {
	const dates = data.map((point) => point.date);
	const first = dates.reduce((a, b) => (a < b ? a : b));
	const last = dates.reduce((a, b) => (a > b ? a : b));
	const from = band.from > first ? band.from : first;
	const to = band.to < last ? band.to : last;
	return from > to ? null : { ...band, from, to };
}

type Row = Record<string, unknown>;

/** Row keys the chart owns; a series key may not use them. */
const reservedKeys = ["day", "date", "partial", "gap"];
const partialOpacity = 0.4;
const MAX_TICKS = 7;

/** `[low, high]` when the point has both ends, else `null` (the area breaks there). */
function rangeOf(point: ChartPoint, range: ChartRange): [number, number] | null {
	const low = point.values[range.low];
	const high = point.values[range.high];
	return typeof low === "number" && typeof high === "number" ? [low, high] : null;
}

/** Rows in calendar order with a `gap` row, empty of values, one step after a reading whenever the next is further than `stepDays` away, so a line breaks there. */
function buildRows(data: readonly ChartPoint[], series: readonly ChartSeries[], ranges: readonly ChartRange[], stepDays: number): Row[] {
	const rows: Row[] = [];
	for (const point of data) {
		const day = dayNumber(point.date);
		const previous = rows.at(-1);
		if (previous !== undefined && day - (previous.day as number) > stepDays) {
			const gapDay = (previous.day as number) + stepDays;
			rows.push({ day: gapDay, date: dayString(gapDay), gap: true, ...Object.fromEntries([...series.map((s) => s.key), ...ranges.map((range) => range.key)].map((key) => [key, null])) });
		}

		rows.push({ day, date: point.date, partial: point.partial, ...point.values, ...Object.fromEntries(ranges.map((range) => [range.key, rangeOf(point, range)])) });
	}

	return rows;
}

/** The x domain: the first to the last day of the data, padded by half a step, rounded up to whole days for bars (so the end bars are whole) and for a single day. */
function xDomain(rows: readonly Row[], series: readonly ChartSeries[], stepDays: number): [number, number] {
	const days = rows.map((row) => row.day as number);
	const lo = Math.min(...days);
	const hi = Math.max(...days);
	const pad = series.some((s) => s.kind === "bar") || lo === hi ? Math.ceil(stepDays / 2) : 0;
	return [lo - pad, hi + pad];
}

/** Whole-day ticks on the days that have a reading, each day once, thinned to at most `MAX_TICKS`. */
function xTicks(rows: readonly Row[], [lo, hi]: [number, number]): number[] {
	const days = [...new Set(rows.filter((row) => row.gap !== true).map((row) => row.day as number))].filter((day) => day >= lo && day <= hi);
	const stride = Math.ceil(days.length / MAX_TICKS);
	return days.filter((_, index) => index % stride === 0);
}

/** The y axis width: the rotated unit label plus the widest tick drawn (the domain ends when recharts picks the ticks); a bar axis may round its top up to one more digit. */
function axisWidth({ domain, ticks }: YScale, rows: readonly Row[], series: readonly ChartSeries[]): number {
	const [lo, hi] = domain;
	const top = hi === "auto" ? Math.max(0, ...rows.flatMap((row) => series.map((s) => row[s.key]).filter((value): value is number => typeof value === "number"))) : hi;
	const labels = ticks?.map((tick) => formatDecimal(tick)) ?? [formatDecimal(lo), formatDecimal(top)];
	const chars = Math.max(...labels.map((label) => label.length)) + (hi === "auto" ? 1 : 0);
	return Math.ceil(labelWidth + chars * tickCharWidth + 8);
}

interface DotProps {
	key?: Key | null;
	index?: number;
	cx?: number;
	cy?: number;
}

/**
 * The dot of a line or point series at one row: a point series always has one; a line only where it cannot draw the value (the neighbouring rows have none, or
 * sit on its own day) and for a partial point. A partial point is hollow.
 */
function seriesDot({ key, index, cx, cy }: DotProps, rows: readonly Row[], s: ChartSeries): ReactElement<SVGElement> {
	const row = index === undefined ? undefined : rows[index];
	if (index === undefined || row === undefined || cx === undefined || cy === undefined || row[s.key] == null) {
		return <g key={key ?? undefined} />;
	}

	const joined = (i: number) => rows[i]?.[s.key] != null && rows[i].day !== row.day;
	const partial = typeof row.partial === "string";
	const sameDay = (i: number) => rows[i]?.[s.key] != null && rows[i].day === row.day;
	if (s.kind === "line" && !partial && !sameDay(index - 1) && !sameDay(index + 1) && (joined(index - 1) || joined(index + 1))) {
		return <g key={key ?? undefined} />;
	}

	const color = `var(--chart-${s.color})`;
	return <circle key={key ?? undefined} className="recharts-line-dot" cx={cx} cy={cy} r={dotRadius} fill={partial ? "var(--surface)" : color} stroke={partial ? color : "none"} strokeWidth={2} />;
}

function hasValue(data: readonly ChartPoint[], series: readonly ChartSeries[]): boolean {
	return data.some((point) => series.some((s) => point.values[s.key] != null));
}

function rangeText(point: ChartPoint, range: ChartRange): string {
	const value = rangeOf(point, range);
	return value === null ? "—" : `${formatDecimal(value[0])}–${formatDecimal(value[1])}`;
}

/** A time-series chart of local days: lines and bars in `--chart-*` colours, one unit on the y axis, the exact value in the tooltip. */
export function TimeSeriesChart({ title, unit, series, data, bands = [], ranges = [], stepDays = 1 }: TimeSeriesChartProps) {
	if (series.some((s) => reservedKeys.includes(s.key))) {
		throw new Error(`A series key may not be one of ${reservedKeys.join(", ")}`);
	}

	const owned = [...reservedKeys, ...series.map((s) => s.key), ...ranges.flatMap((range) => [range.low, range.high])];
	if (ranges.some((range, index) => owned.includes(range.key) || ranges.findIndex((other) => other.key === range.key) !== index)) {
		throw new Error("A range key may not be a series key, a range end, a reserved key or another range's key");
	}

	const rows = data.length === 0 ? [] : buildRows(data, series, ranges, stepDays);
	const empty = !hasValue(data, series);
	const domain = rows.length === 0 ? undefined : xDomain(rows, series, stepDays);
	const clipped = empty ? [] : bands.map((band) => clipBand(band, data)).filter((band) => band !== null);
	const scale = yScale(series, rows, ranges);
	const names = series.map((s) => s.label).join(", ");

	return (
		<figure className="border-hairline bg-surface rounded-lg border p-4">
			<figcaption className="mb-2">
				<h3 className="text-sm font-medium">{title}</h3>
			</figcaption>
			{empty ? (
				<p className="text-muted flex items-center justify-center text-sm" style={{ height: HEIGHT }}>
					{noData}
				</p>
			) : (
				<>
					<div role="img" aria-label={`${title}, ${names} in ${unit}, ${data.length} points`}>
						<ResponsiveContainer width="100%" height={HEIGHT} initialDimension={initialDimension}>
							<ComposedChart data={rows} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
								<CartesianGrid stroke="var(--hairline)" vertical={false} />
								<XAxis
									dataKey="day"
									type="number"
									allowDecimals={false}
									domain={domain}
									ticks={domain === undefined ? undefined : xTicks(rows, domain)}
									tick={axisTick}
									stroke="var(--hairline-strong)"
									tickFormatter={(day: number) => formatShortDay(dayString(day))}
									minTickGap={24}
								/>
								<YAxis
									tick={axisTick}
									stroke="var(--hairline-strong)"
									width={axisWidth(scale, rows, series)}
									domain={scale.domain}
									ticks={scale.ticks === undefined ? undefined : [...scale.ticks]}
									allowDataOverflow={false}
									label={{ ...axisLabel, value: unit }}
								/>
								{clipped.map((band) => (
									<ReferenceArea key={`${band.label}-${band.from}`} x1={dayNumber(band.from)} x2={dayNumber(band.to)} fill={bandFill[band.tone]} fillOpacity={1} ifOverflow="visible" />
								))}
								{ranges.map((range) => (
									<Area
										key={range.key}
										dataKey={range.key}
										name={range.label}
										type="linear"
										stroke="none"
										fill={bandFill[range.tone]}
										fillOpacity={1}
										connectNulls={false}
										activeDot={false}
										legendType="square"
										isAnimationActive={false}
									/>
								))}
								<Tooltip content={(props) => <ChartTooltip {...props} unit={unit} />} />
								<Legend
									wrapperStyle={{ color: "var(--text-secondary)", fontSize: 12 }}
									formatter={(value: string, entry) => (ranges.some((range) => range.key === entry.dataKey) ? <span style={{ color: "var(--text-secondary)" }}>{value}</span> : value)}
								/>
								{series.map((s) =>
									s.kind === "bar" ? (
										<Bar key={s.key} dataKey={s.key} name={s.label} fill={`var(--chart-${s.color})`} isAnimationActive={false}>
											{rows.map((row, index) => (
												<Cell key={index} fillOpacity={typeof row.partial === "string" ? partialOpacity : 1} />
											))}
										</Bar>
									) : s.kind === "point" ? (
										<Line
											key={s.key}
											dataKey={s.key}
											name={s.label}
											stroke={`var(--chart-${s.color})`}
											strokeWidth={0}
											strokeOpacity={0}
											dot={(props: DotProps) => seriesDot(props, rows, s)}
											activeDot={{ r: dotRadius, fill: `var(--chart-${s.color})`, stroke: "none" }}
											legendType="circle"
											connectNulls={false}
											isAnimationActive={false}
										/>
									) : (
										<Line
											key={s.key}
											dataKey={s.key}
											name={s.label}
											stroke={`var(--chart-${s.color})`}
											strokeWidth={2}
											dot={(props: DotProps) => seriesDot(props, rows, s)}
											connectNulls={false}
											isAnimationActive={false}
										/>
									),
								)}
							</ComposedChart>
						</ResponsiveContainer>
					</div>
					{clipped.length > 0 && (
						<ul aria-label={`${title} bands`} className="sr-only">
							{clipped.map((band) => (
								<li key={`${band.label}-${band.from}`}>{`${band.label}: ${formatDayRange(band.from, band.to)}`}</li>
							))}
						</ul>
					)}
					<div className="sr-only">
						<table aria-label={title}>
							<thead>
								<tr>
									<th>Date</th>
									{series.map((s) => (
										<th key={s.key}>{`${s.label} (${unit})`}</th>
									))}
									{ranges.map((range) => (
										<th key={range.key}>{`${range.label} (${unit})`}</th>
									))}
								</tr>
							</thead>
							<tbody>
								{data.map((point, index) => (
									// Rows are positional: a body day can have several readings, so the date is not unique.
									<tr key={index}>
										<td>{point.partial === undefined ? formatLocalDay(point.date) : `${formatLocalDay(point.date)} (${point.partial})`}</td>
										{series.map((s) => (
											<td key={s.key}>{point.values[s.key] == null ? "—" : formatDecimal(point.values[s.key] as number)}</td>
										))}
										{ranges.map((range) => (
											<td key={range.key}>{rangeText(point, range)}</td>
										))}
									</tr>
								))}
							</tbody>
						</table>
					</div>
				</>
			)}
		</figure>
	);
}
