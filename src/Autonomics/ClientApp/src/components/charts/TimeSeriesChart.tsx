import type { Key, ReactElement, SVGProps } from "react";
import { Area, Bar, CartesianGrid, Cell, ComposedChart, DefaultZIndexes, Legend, Line, ReferenceArea, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { formatDecimal } from "../../format/number";
import { formatDayRange, formatLocalDay, formatShortDay } from "../../format/time";
import { dayNumber, dayString } from "./calendar";
import { ChartTooltip } from "./ChartTooltip";
import type { ChartBand, ChartMarker, ChartMarkers, ChartPoint, ChartRange, ChartReference, ChartSeries, ChartStatus } from "./types";
import { decimalsOf, formatHeaderValue, formatTick } from "./units";
import { columnTops, yScale, type YScale } from "./yDomain";

const HEIGHT = 240;
const axisTick = { fill: "var(--text-muted)", fontSize: 12 };
const dotRadius = 3;
const MIN_BAR_WIDTH = 6;
const tickCharWidth = 7.5;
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
	/** Fixed references on the y axis (a constant band, a dashed threshold line); they extend the y domain, are no legend entry and are listed for the screen reader. */
	references?: readonly ChartReference[];
	/** A muted note after the header value (`Basal median 1,712 kcal`); not shown on an empty chart. */
	note?: string;
	/** Calendar days between consecutive readings of a regular series (7 for weekly); readings further apart break the line. Default 1. */
	stepDays?: number;
	/** The plot height in px, also of the empty state. Default 240. */
	height?: number;
	/** Marked days (a tagged day), clipped to the first and last date of `data`: a dashed muted line behind the series, a key under the plot and a screen-reader list. */
	markers?: ChartMarkers;
	/** Points on or after this day (`YYYY-MM-DD`, the user's local today) are drawn but left out of the headline; opt-in, so an unfinished morning reading never hides a completed one. */
	headlineBefore?: string;
	/** Decimals of the headline average; the default is the unit's, at least one. */
	headlineAvgDecimals?: number;
}

/** The dot colour and key swatch of a status tone; neutral is the muted text colour, as is a point without status. */
const toneColor = { good: "var(--good)", caution: "var(--caution)", bad: "var(--bad)", neutral: "var(--text-muted)" } as const;
const toneSwatch = { good: "bg-good", caution: "bg-caution", bad: "bg-bad", neutral: "bg-muted" } as const;
const toneOrder = ["good", "caution", "bad", "neutral"] as const;

/** The translucent band token of a tone, so the grid and neighbouring bands show through in both themes. */
const bandFill = { good: "var(--chart-band-positive)", bad: "var(--chart-band-negative)", neutral: "var(--chart-band-neutral)" } as const;

/** The band clipped to the first and last day of the data; `null` when none of it is left. Dates are `YYYY-MM-DD`, so they compare as text. */
function clipBand(band: ChartBand, data: readonly ChartPoint[]): ChartBand | null {
	const dates = data.map((point) => point.date);
	const first = dates.reduce((a, b) => (a < b ? a : b));
	const last = dates.reduce((a, b) => (a > b ? a : b));
	const from = band.from > first ? band.from : first;
	const to = band.to < last ? band.to : last;
	return from > to ? null : { ...band, from, to };
}

/** The marked days between the first and last day of the data, in the given order; one outside the data is left out. */
function clipMarkers(days: readonly ChartMarker[], data: readonly ChartPoint[]): ChartMarker[] {
	const dates = data.map((point) => point.date);
	const first = dates.reduce((a, b) => (a < b ? a : b));
	const last = dates.reduce((a, b) => (a > b ? a : b));
	return days.filter((day) => day.date >= first && day.date <= last);
}

/** Markers draw above the bands and ranges (`area`, 100) and below the cursor, bars, lines and dots (200 and up), so they never cover a value. */
const markerZIndex = DefaultZIndexes.area + 50;

type Row = Record<string, unknown>;

/** Row keys the chart owns; a series key may not use them. */
const reservedKeys = ["day", "date", "partial", "gap", "status"];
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

		rows.push({ day, date: point.date, partial: point.partial, status: point.status, ...point.values, ...Object.fromEntries(ranges.map((range) => [range.key, rangeOf(point, range)])) });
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

/** The y axis width: the widest tick drawn as formatted (the domain ends when recharts picks the ticks); a bar axis may round its top up to one more digit. */
function axisWidth({ domain, ticks }: YScale, rows: readonly Row[], series: readonly ChartSeries[], decimals: number): number {
	const [lo, hi] = domain;
	const top = hi === "auto" ? Math.max(0, ...rows.flatMap((row) => columnTops(row, series))) : hi;
	const labels = ticks?.map((tick) => formatTick(tick, decimals)) ?? [formatTick(lo, decimals), formatTick(top, decimals)];
	const chars = Math.max(...labels.map((label) => label.length)) + (hi === "auto" ? 1 : 0);
	return Math.ceil(chars * tickCharWidth + 8);
}

type Measure = number | string | undefined;

interface BarShapeProps {
	x?: Measure;
	y?: Measure;
	width?: Measure;
	height?: Measure;
	fill?: string;
	fillOpacity?: Measure;
}

/** A stacked bar at least `MIN_BAR_WIDTH` wide, centred on its slot: bars are sized from the smallest gap of the calendar and are slivers over a long range. */
function stackedBar(props: BarShapeProps): ReactElement<SVGElement> {
	const [x, y, width, height] = [props.x, props.y, props.width, props.height].map(Number);
	if (!(height > 0) || !(width > 0)) {
		return <g />;
	}

	const wide = Math.max(width, MIN_BAR_WIDTH);
	return <rect x={x - (wide - width) / 2} y={y} width={wide} height={height} fill={props.fill} fillOpacity={props.fillOpacity} />;
}

interface DotProps {
	key?: Key | null;
	index?: number;
	cx?: number;
	cy?: number;
}

/** For each row, whether the series has a value on a day other than that row's day: the `connect` dot rule's answer, computed once per chart instead of per dot. */
function otherDayValues(rows: readonly Row[], s: ChartSeries): boolean[] {
	const byDay = new Map<number, boolean>();
	for (const row of rows) {
		const day = row.day as number;
		byDay.set(day, (byDay.get(day) ?? false) || row[s.key] != null);
	}

	const withValue = [...byDay.values()].filter(Boolean).length;
	return rows.map((row) => withValue - (byDay.get(row.day as number) ? 1 : 0) > 0);
}

/**
 * The dot of a line or point series at one row: a point series always has one; a line only where it cannot draw the value (the neighbouring rows have none, or
 * sit on its own day, or when it asks for `dots` and is sparse) and for a partial point. A partial point is hollow. A series coloured `byStatus` fills the dot with its point's tone.
 * `joinedDays` answers the `connect` rule per row: whether any other day has a value of the series.
 */
function seriesDot({ key, index, cx, cy }: DotProps, rows: readonly Row[], s: ChartSeries, byStatus: boolean, dots: boolean, joinedDays: readonly boolean[]): ReactElement<SVGElement> {
	const row = index === undefined ? undefined : rows[index];
	if (index === undefined || row === undefined || cx === undefined || cy === undefined || row[s.key] == null) {
		return <g key={key ?? undefined} />;
	}

	const anyOtherDay = joinedDays[index];
	const joined = (i: number) => (s.connect === true ? anyOtherDay : rows[i]?.[s.key] != null && rows[i].day !== row.day);
	const partial = typeof row.partial === "string";
	const sameDay = (i: number) => rows[i]?.[s.key] != null && rows[i].day === row.day;
	if (s.kind === "line" && !dots && !partial && (s.connect === true || (!sameDay(index - 1) && !sameDay(index + 1))) && (joined(index - 1) || joined(index + 1))) {
		return <g key={key ?? undefined} />;
	}

	const status = (row.status as Readonly<Record<string, ChartStatus>> | undefined)?.[s.key];
	const color = byStatus ? toneColor[status?.tone ?? "neutral"] : `var(--chart-${s.color})`;
	return (
		<circle
			key={key ?? undefined}
			className="recharts-line-dot"
			cx={cx}
			cy={cy}
			r={dotRadius}
			fill={partial ? "var(--surface)" : color}
			fillOpacity={s.muted === true ? partialOpacity : undefined}
			stroke={partial ? color : "none"}
			strokeWidth={2}
		/>
	);
}

/** Whether the series has a value on fewer than half of the calendar days between its first and last reading: only then are its `dots` drawn, a daily series would be a string of beads. */
function isSparse(rows: readonly Row[], s: ChartSeries): boolean {
	const days = new Set(rows.filter((row) => row[s.key] != null).map((row) => row.day as number));
	if (days.size === 0) {
		return false;
	}

	return days.size * 2 < Math.max(...days) - Math.min(...days) + 1;
}

/**
 * The header text: the latest value with its unit and the average of the first non-dashed series (its label first when there are two or more series), both over
 * the points that are not partial and before `headlineBefore` (when given); `null` without such a value. The average uses `headlineAvgDecimals` when given,
 * else the unit's decimals with a floor of one. Values of 10,000 or more are grouped.
 */
function headerText(data: readonly ChartPoint[], series: readonly ChartSeries[], unit: string, headlineBefore?: string, headlineAvgDecimals?: number): string | null {
	const lead = series.find((s) => s.dashed !== true);
	if (lead === undefined) {
		return null;
	}

	const readings = data
		.filter((point) => point.partial === undefined && (headlineBefore === undefined || point.date < headlineBefore) && typeof point.values[lead.key] === "number")
		.map((point) => ({ date: point.date, value: point.values[lead.key] as number }));
	if (readings.length === 0) {
		return null;
	}

	const decimals = decimalsOf(unit);
	const latest = readings.reduce((a, b) => (b.date >= a.date ? b : a));
	const mean = readings.reduce((sum, reading) => sum + reading.value, 0) / readings.length;
	const name = series.length >= 2 ? `${lead.label} ` : "";
	return `${name}${formatHeaderValue(latest.value, decimals)} ${unit} · avg ${formatHeaderValue(mean, headlineAvgDecimals ?? Math.max(decimals, 1))}`;
}

const referenceLabel = { fill: "var(--text-muted)", fontSize: 11 } as const;

function referenceValues(reference: ChartReference): number[] {
	return reference.kind === "band" ? [reference.from, reference.to] : [reference.value];
}

/** A reference in the sr-only list: `Alert: 70 bpm`, `Athlete range: 30–36 bpm`. */
function referenceText(reference: ChartReference, unit: string): string {
	const decimals = decimalsOf(unit);
	const value = reference.kind === "band" ? `${formatDecimal(reference.from, decimals)}–${formatDecimal(reference.to, decimals)}` : formatDecimal(reference.value, decimals);
	return `${reference.label}: ${value} ${unit}`;
}

function hasStatus(data: readonly ChartPoint[], s: ChartSeries): boolean {
	return s.kind === "point" && data.some((point) => point.status?.[s.key] !== undefined);
}

/** The distinct (tone, label) pairs of the status points, good first and neutral last, each pair once. */
function statusKey(data: readonly ChartPoint[], series: readonly ChartSeries[]): ChartStatus[] {
	const pairs = data.flatMap((point) => series.filter((s) => s.kind === "point").flatMap((s) => point.status?.[s.key] ?? []));
	const distinct = pairs.filter((pair, index) => pairs.findIndex((other) => other.tone === pair.tone && other.label === pair.label) === index);
	return toneOrder.flatMap((tone) => distinct.filter((pair) => pair.tone === tone));
}

function hasValue(data: readonly ChartPoint[], series: readonly ChartSeries[]): boolean {
	return data.some((point) => series.some((s) => point.values[s.key] != null));
}

/** A series value in the hidden table: `55`, `55 (Balanced)` for a status point, `—` without a value. */
function cellText(point: ChartPoint, key: string, unit: string): string {
	const value = point.values[key];
	if (value == null) {
		return "—";
	}

	const status = point.status?.[key];
	const text = formatDecimal(value, decimalsOf(unit));
	return status === undefined ? text : `${text} (${status.label})`;
}

function rangeText(point: ChartPoint, range: ChartRange, unit: string): string {
	const value = rangeOf(point, range);
	return value === null ? "—" : `${formatDecimal(value[0], decimalsOf(unit))}–${formatDecimal(value[1], decimalsOf(unit))}`;
}

/** A time-series chart of local days: lines and bars in `--chart-*` colours, the unit in the header, the exact value in the tooltip. */
export function TimeSeriesChart({ title, unit, series, data, bands = [], ranges = [], references = [], note, stepDays = 1, height = HEIGHT, markers, headlineBefore, headlineAvgDecimals }: TimeSeriesChartProps) {
	if (series.some((s) => reservedKeys.includes(s.key))) {
		throw new Error(`A series key may not be one of ${reservedKeys.join(", ")}`);
	}

	const owned = [...reservedKeys, ...series.map((s) => s.key), ...ranges.flatMap((range) => [range.low, range.high])];
	if (ranges.some((range, index) => owned.includes(range.key) || ranges.findIndex((other) => other.key === range.key) !== index)) {
		throw new Error("A range key may not be a series key, a range end, a reserved key or another range's key");
	}

	const initialDimension = { width: 640, height };
	const rows = data.length === 0 ? [] : buildRows(data, series, ranges, stepDays);
	const empty = !hasValue(data, series);
	const domain = rows.length === 0 ? undefined : xDomain(rows, series, stepDays);
	const clipped = empty ? [] : bands.map((band) => clipBand(band, data)).filter((band) => band !== null);
	const marked = empty || markers === undefined ? [] : clipMarkers(markers.days, data);
	const decimals = decimalsOf(unit);
	const scale = yScale(series, rows, ranges, decimals, references.flatMap(referenceValues));
	const keyed = statusKey(data, series);
	const byStatus = new Set(series.filter((s) => hasStatus(data, s)).map((s) => s.key));
	const names = series.map((s) => s.label).join(", ");
	const headline = empty ? null : headerText(data, series, unit, headlineBefore, headlineAvgDecimals);
	const dotted = new Set(series.filter((s) => s.dots === true && isSparse(rows, s)).map((s) => s.key));
	const legendEntries = series.filter((s) => !byStatus.has(s.key)).length + ranges.length;

	return (
		<figure className="border-hairline bg-surface rounded-lg border p-4">
			<figcaption className="mb-2 flex flex-wrap items-baseline justify-between gap-x-3 gap-y-0.5">
				<h3 className="text-sm font-medium">{title}</h3>
				{(headline !== null || (!empty && note !== undefined)) && (
					<p className="text-secondary text-sm tabular-nums">
						{headline !== null && <span>{headline}</span>}
						{!empty && note !== undefined && <span className={headline === null ? "text-muted" : "text-muted ml-3"}>{note}</span>}
					</p>
				)}
			</figcaption>
			{empty ? (
				<p className="text-muted flex items-center justify-center text-sm" style={{ height }}>
					{noData}
				</p>
			) : (
				<>
					<div role="img" aria-label={`${title}, ${names} in ${unit}, ${data.length} points`}>
						<ResponsiveContainer width="100%" height={height} initialDimension={initialDimension}>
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
									width={axisWidth(scale, rows, series, decimals)}
									domain={scale.domain}
									ticks={scale.ticks === undefined ? undefined : [...scale.ticks]}
									allowDataOverflow={false}
									allowDecimals={decimals > 0}
									tickFormatter={(tick: number) => formatTick(tick, decimals)}
								/>
								{clipped.map((band) => (
									<ReferenceArea key={`${band.label}-${band.from}`} x1={dayNumber(band.from)} x2={dayNumber(band.to)} fill={bandFill[band.tone]} fillOpacity={1} ifOverflow="visible" />
								))}
								{marked.map((day) => (
									<ReferenceLine
										key={`marker-${day.date}`}
										className="chart-marker"
										x={dayNumber(day.date)}
										stroke="var(--text-muted)"
										strokeDasharray="2 3"
										zIndex={markerZIndex}
										// The shape is the line's own: the <title> must be its first child for the native tooltip to fire.
										shape={(lineProps: SVGProps<SVGLineElement>) => (
											<line {...lineProps} className="recharts-reference-line-line">
												<title>{`${formatLocalDay(day.date)}: ${day.label}`}</title>
											</line>
										)}
									/>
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
								{references.map((reference) =>
									reference.kind === "band" ? (
										<ReferenceArea
											key={`${reference.label}-${reference.from}-${reference.to}`}
											y1={reference.from}
											y2={reference.to}
											fill={bandFill[reference.tone]}
											fillOpacity={1}
											ifOverflow="visible"
											label={{ ...referenceLabel, value: reference.label, position: "insideTopLeft" }}
										/>
									) : (
										<ReferenceLine
											key={`${reference.label}-${reference.value}`}
											y={reference.value}
											stroke="var(--text-muted)"
											strokeDasharray="4 4"
											ifOverflow="visible"
											label={{ ...referenceLabel, value: reference.label, position: "insideTopRight" }}
										/>
									),
								)}
								<Tooltip content={(props) => <ChartTooltip {...props} unit={unit} markers={marked} />} />
								{legendEntries >= 2 && (
									<Legend
										wrapperStyle={{ color: "var(--text-secondary)", fontSize: 12 }}
										formatter={(value: string, entry) => (ranges.some((range) => range.key === entry.dataKey) ? <span style={{ color: "var(--text-secondary)" }}>{value}</span> : value)}
									/>
								)}
								{series.map((s) => {
									if (s.kind === "bar") {
										return (
											<Bar key={s.key} dataKey={s.key} name={s.label} fill={`var(--chart-${s.color})`} stackId={s.stack} shape={s.stack === undefined ? undefined : stackedBar} isAnimationActive={false}>
												{rows.map((row, index) => (
													<Cell key={index} fillOpacity={typeof row.partial === "string" ? partialOpacity : 1} />
												))}
											</Bar>
										);
									}

									// Only a `connect` series reads it (seriesDot's `joined`); computing it for the others is wasted work per series.
									const joinedDays: readonly boolean[] = s.connect === true ? otherDayValues(rows, s) : [];
									return s.kind === "point" ? (
										<Line
											key={s.key}
											dataKey={s.key}
											name={s.label}
											stroke={`var(--chart-${s.color})`}
											strokeWidth={0}
											strokeOpacity={0}
											dot={(props: DotProps) => seriesDot(props, rows, s, byStatus.has(s.key), false, joinedDays)}
											activeDot={{ r: dotRadius, fill: `var(--chart-${s.color})`, stroke: "none" }}
											legendType={byStatus.has(s.key) ? "none" : "circle"}
											connectNulls={false}
											isAnimationActive={false}
										/>
									) : (
										<Line
											key={s.key}
											dataKey={s.key}
											name={s.label}
											stroke={`var(--chart-${s.color})`}
											strokeWidth={s.thin === true ? 1 : 2}
											strokeDasharray={s.dashed === true ? "4 4" : undefined}
											legendType={s.dashed === true ? "plainline" : undefined}
											dot={(props: DotProps) => seriesDot(props, rows, s, false, dotted.has(s.key), joinedDays)}
											activeDot={{ r: dotRadius, fill: `var(--chart-${s.color})`, stroke: "none" }}
											connectNulls={s.connect === true}
											isAnimationActive={false}
										/>
									);
								})}
							</ComposedChart>
						</ResponsiveContainer>
					</div>
					{keyed.length > 0 && (
						<div className="text-secondary mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-xs">
							{/* The legend has no icon for a status series: no one colour is its dots'; its name leads the status key. */}
							<span>
								{series
									.filter((s) => byStatus.has(s.key))
									.map((s) => s.label)
									.join(", ")}
							</span>
							<ul aria-label={`${title} point colours`} className="flex flex-wrap gap-x-4 gap-y-1">
								{keyed.map((pair) => (
									<li key={`${pair.tone}-${pair.label}`} className="flex items-center gap-1.5">
										<span aria-hidden className={`${toneSwatch[pair.tone]} inline-block size-2.5 rounded-full`} />
										{pair.label}
									</li>
								))}
							</ul>
						</div>
					)}
					{markers !== undefined && marked.length > 0 && (
						<>
							<p className="text-secondary mt-2 flex items-center justify-center gap-1.5 text-xs">
								<span aria-hidden className="border-muted inline-block h-3 border-l border-dashed" />
								{markers.name}
							</p>
							<ul aria-label={`${title} markers`} className="sr-only">
								{marked.map((day) => (
									<li key={day.date}>{`${formatLocalDay(day.date)}: ${day.label}`}</li>
								))}
							</ul>
						</>
					)}
					{clipped.length > 0 && (
						<ul aria-label={`${title} bands`} className="sr-only">
							{clipped.map((band) => (
								<li key={`${band.label}-${band.from}`}>{`${band.label}: ${formatDayRange(band.from, band.to)}`}</li>
							))}
						</ul>
					)}
					{references.length > 0 && (
						<ul aria-label={`${title} references`} className="sr-only">
							{references.map((reference) => (
								<li key={`${reference.label}-${referenceValues(reference)[0]}`}>{referenceText(reference, unit)}</li>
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
											<td key={s.key}>{cellText(point, s.key, unit)}</td>
										))}
										{ranges.map((range) => (
											<td key={range.key}>{rangeText(point, range, unit)}</td>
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
