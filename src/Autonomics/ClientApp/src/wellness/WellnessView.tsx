import { useState } from "react";
import { describeError } from "../api/client";
import type { DailyWellnessDto, Vo2PhaseDto, Vo2TrendDto, WellnessResponse } from "../api/types";
import { DailyTable, type DailyTableColumn } from "../components/DailyTable";
import { FamilyTabs } from "../components/FamilyTabs";
import { TimeSeriesChart } from "../components/charts/TimeSeriesChart";
import type { ChartPoint } from "../components/charts/types";
import { StatusChip } from "../components/StatusChip";
import { Value } from "../components/Value";
import { formatDecimal, formatSigned, plural } from "../format/number";
import { formatLocalDay } from "../format/time";
import { phaseBands, phaseLabel } from "./phaseBands";
import { familyFor, wellnessFamilies, type WellnessChartSpec, type WellnessFamily, type WellnessKey } from "./wellnessFamilies";

const tabs = wellnessFamilies.map((family) => ({ id: family.id, label: family.label }));

function chartPoints(spec: WellnessChartSpec, days: readonly DailyWellnessDto[]): ChartPoint[] {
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
				...Object.fromEntries(spec.series.map((s) => [s.key, numberOf(day, s.source, s.divisor)])),
			},
			status: Object.keys(status).length === 0 ? undefined : status,
		};
	});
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

const phaseColumns: DailyTableColumn<Vo2PhaseDto>[] = [
	{ key: "kind", header: "Phase", render: (phase) => phaseLabel(phase.kind) },
	{ key: "start", header: "Start", render: (phase) => formatLocalDay(phase.start) },
	{ key: "end", header: "End", render: (phase) => formatLocalDay(phase.end) },
	{ key: "days", header: "Days", numeric: true, render: (phase) => phase.days },
	{ key: "startMean", header: "Start mean (ml/kg/min)", numeric: true, render: (phase) => formatDecimal(phase.startMean) },
	{ key: "endMean", header: "End mean (ml/kg/min)", numeric: true, render: (phase) => formatDecimal(phase.endMean) },
	{ key: "change", header: "Change (ml/kg/min)", numeric: true, render: (phase) => formatSigned(phase.change) },
	{ key: "loadAerobicHighAvg", header: "Aerobic high (load)", numeric: true, render: (phase) => <Value value={phase.loadAerobicHighAvg} format={(v) => formatDecimal(v)} /> },
	{ key: "loadAerobicLowAvg", header: "Aerobic low (load)", numeric: true, render: (phase) => <Value value={phase.loadAerobicLowAvg} format={(v) => formatDecimal(v)} /> },
	{ key: "stressAvg", header: "Stress (score)", numeric: true, render: (phase) => <Value value={phase.stressAvg} format={(v) => formatDecimal(v)} /> },
	{ key: "hrvLastNightMsAvg", header: "HRV (ms)", numeric: true, render: (phase) => <Value value={phase.hrvLastNightMsAvg} format={(v) => formatDecimal(v)} /> },
];

function Vo2Section({ trend }: { trend: Vo2TrendDto | null }) {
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
}

/** The family tabs (always mounted, so focus survives a family change), then the charts of the chosen family and its daily table, or the loading or error state. */
export function WellnessView({ family: familyId, onFamilyChange, data, error = null }: WellnessViewProps) {
	const [onlyWithData, setOnlyWithData] = useState(true);
	const family = familyFor(familyId);
	const withData = data === undefined ? [] : data.days.filter((day) => family.columns.some((column) => day[column.key] !== null));
	const hiddenCount = data === undefined ? 0 : data.days.length - withData.length;
	const rows = data === undefined ? [] : onlyWithData ? withData : data.days;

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
				<WellnessBody family={family} data={data} rows={rows} hiddenCount={hiddenCount} onlyWithData={onlyWithData} onOnlyWithDataChange={setOnlyWithData} />
			)}
		</div>
	);
}

interface WellnessBodyProps {
	family: WellnessFamily;
	data: WellnessResponse;
	rows: readonly DailyWellnessDto[];
	/** The days without a value in this family: the checkbox only exists when there are some. */
	hiddenCount: number;
	onlyWithData: boolean;
	onOnlyWithDataChange: (value: boolean) => void;
}

function WellnessBody({ family, data, rows, hiddenCount, onlyWithData, onOnlyWithDataChange }: WellnessBodyProps) {
	const caption = family.caption?.(data.days) ?? null;
	return (
		<>
			{caption !== null && <p className="text-secondary text-sm">{caption}</p>}
			{family.id === "vo2" && <Vo2Section trend={data.vo2Trend} />}
			<div className="grid gap-4">
				{family.charts.map((chart) => (
					<TimeSeriesChart key={chart.title} title={chart.title} unit={chart.unit} series={chart.series} ranges={chart.ranges} data={chartPoints(chart, data.days)} />
				))}
			</div>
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
