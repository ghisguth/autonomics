import { Bar, CartesianGrid, ComposedChart, Legend, Line, ResponsiveContainer, Tooltip, XAxis, YAxis, type TooltipContentProps } from "recharts";
import { formatDecimal } from "../../format/number";
import { formatLocalDay, formatShortDay } from "../../format/time";
import type { ChartPoint, ChartSeries } from "./types";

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
}

function hasValue(data: readonly ChartPoint[]): boolean {
	return data.some((point) => Object.values(point.values).some((value) => value !== null));
}

function ChartTooltip({ active, payload, label, unit }: Partial<TooltipContentProps> & { unit: string }) {
	if (!active || !payload || payload.length === 0) {
		return null;
	}

	return (
		<div className="border-hairline bg-surface text-primary rounded-md border p-2 text-xs shadow-sm">
			<p className="font-medium">{formatLocalDay(String(label))}</p>
			{payload.map((entry) => (
				<p key={String(entry.dataKey)} className="tabular-nums" style={{ color: entry.color }}>
					{entry.name}: {typeof entry.value === "number" ? `${formatDecimal(entry.value)} ${unit}` : "—"}
				</p>
			))}
		</div>
	);
}

/** A time-series chart of local days: lines and bars in `--chart-*` colours, one unit on the y axis, the exact value in the tooltip. */
export function TimeSeriesChart({ title, unit, series, data }: TimeSeriesChartProps) {
	const rows = data.map((point) => ({ date: point.date, ...point.values }));
	const empty = !hasValue(data);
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
							{data.map((point) => (
								<tr key={point.date}>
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
