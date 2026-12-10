import { Bar, CartesianGrid, ComposedChart, Legend, Line, ReferenceArea, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { formatDecimal } from "../../format/number";
import { formatDayRange, formatLocalDay, formatShortDay } from "../../format/time";
import { ChartTooltip } from "./ChartTooltip";
import type { ChartBand, ChartPoint, ChartSeries } from "./types";

const HEIGHT = 240;
const initialDimension = { width: 640, height: HEIGHT };
const axisTick = { fill: "var(--text-muted)", fontSize: 12 };
const noData = "No data in this range";

interface TimeSeriesChartProps {
	title: string;
	/** The one unit of the y axis, `km`, `ms`; every series shares it. */
	unit: string;
	series: readonly ChartSeries[];
	data: readonly ChartPoint[];
	/** Shaded spans, clipped to the first and last date of `data`; one outside the data is left out. */
	bands?: readonly ChartBand[];
}

const bandFill = { good: "var(--good-subtle)", bad: "var(--bad-subtle)", neutral: "var(--surface-muted)" } as const;

/** The band moved onto dates the axis has: from its first data date on or after `from` to its last on or before `to`; `null` when none is left. */
function clipBand(band: ChartBand, data: readonly ChartPoint[]): ChartBand | null {
	const dates = data.map((point) => point.date);
	const from = dates.find((date) => date >= band.from);
	const to = dates.filter((date) => date <= band.to).at(-1);
	return from === undefined || to === undefined || from > to ? null : { ...band, from, to };
}

function hasValue(data: readonly ChartPoint[]): boolean {
	return data.some((point) => Object.values(point.values).some((value) => value !== null));
}

/** A time-series chart of local days: lines and bars in `--chart-*` colours, one unit on the y axis, the exact value in the tooltip. */
export function TimeSeriesChart({ title, unit, series, data, bands = [] }: TimeSeriesChartProps) {
	const rows = data.map((point) => ({ date: point.date, ...point.values }));
	const empty = !hasValue(data);
	const clipped = bands.map((band) => clipBand(band, data)).filter((band) => band !== null);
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
								<XAxis dataKey="date" tick={axisTick} stroke="var(--hairline-strong)" tickFormatter={formatShortDay} minTickGap={24} />
								<YAxis tick={axisTick} stroke="var(--hairline-strong)" width={48} unit={` ${unit}`} />
								{clipped.map((band) => (
									<ReferenceArea key={`${band.label}-${band.from}`} x1={band.from} x2={band.to} fill={bandFill[band.tone]} fillOpacity={1} ifOverflow="visible" />
								))}
								<Tooltip content={(props) => <ChartTooltip {...props} unit={unit} />} />
								<Legend wrapperStyle={{ color: "var(--text-secondary)", fontSize: 12 }} />
								{series.map((s) =>
									s.kind === "bar" ? (
										<Bar key={s.key} dataKey={s.key} name={s.label} fill={`var(--chart-${s.color})`} isAnimationActive={false} />
									) : (
										<Line key={s.key} dataKey={s.key} name={s.label} stroke={`var(--chart-${s.color})`} strokeWidth={2} dot={false} connectNulls={false} isAnimationActive={false} />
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
					<table aria-label={title} className="sr-only">
						<thead>
							<tr>
								<th>Date</th>
								{series.map((s) => (
									<th key={s.key}>{`${s.label} (${unit})`}</th>
								))}
							</tr>
						</thead>
						<tbody>
							{data.map((point, index) => (
								// Rows are positional: a body day can have several readings, so the date is not unique.
								<tr key={index}>
									<td>{formatLocalDay(point.date)}</td>
									{series.map((s) => (
										<td key={s.key}>{point.values[s.key] == null ? "—" : formatDecimal(point.values[s.key] as number)}</td>
									))}
								</tr>
							))}
						</tbody>
					</table>
				</>
			)}
		</figure>
	);
}
