import { useState, type ReactNode } from "react";
import type { BodyGoalDto, BodyMeasurementDto } from "../api/types";
import { DailyTable, type DailyTableColumn } from "../components/DailyTable";
import { FamilyTabs } from "../components/FamilyTabs";
import { TimeSeriesChart } from "../components/charts/TimeSeriesChart";
import type { ChartPoint } from "../components/charts/types";
import { Value } from "../components/Value";
import { formatLocalDay } from "../format/time";
import { ChangeStrip } from "./ChangeStrip";
import { GoalCard } from "./GoalCard";
import { TapeChange } from "./TapeChange";
import { bodyFamilies, bodyFamilyFor, noTargets, type BodyChartSpec, type BodyFamily, type BodyTargets } from "./bodyFamilies";

const tabs = bodyFamilies.map((family) => ({ id: family.id, label: family.label }));

/** The `HH:MM` of a `measuredLocal` as written (no offset), never parsed as an instant. */
function timeOf(measuredLocal: string): string {
	return /(\d{2}:\d{2})/.exec(measuredLocal)?.[1] ?? measuredLocal;
}

/** The last reading of each date, in API order (ANALYTICS.md §2: daily views take the last reading of the day). */
function lastPerDate(rows: readonly BodyMeasurementDto[]): BodyMeasurementDto[] {
	const byDate = new Map<string, BodyMeasurementDto>();
	for (const row of rows) {
		byDate.set(row.date, row);
	}

	return [...byDate.values()];
}

function chartPoints(spec: BodyChartSpec, rows: readonly BodyMeasurementDto[]): ChartPoint[] {
	return rows.map((row) => ({ date: row.date, values: Object.fromEntries(spec.series.map((s) => [s.key, s.value(row)])) }));
}

/** A tape range of this many readings or fewer shows the change table instead of the charts. */
const SPARSE_TAPE_READINGS = 2;

const COMPACT_HEIGHT = 160;

function charts(specs: readonly BodyChartSpec[], rows: readonly BodyMeasurementDto[], targets: BodyTargets) {
	return specs.map((chart) => (
		<TimeSeriesChart key={chart.title} title={chart.title} unit={chart.unit} series={chart.series} references={chart.references?.(targets)} data={chartPoints(chart, rows)} height={chart.compact === true ? COMPACT_HEIGHT : undefined} />
	));
}

function columnsOf(family: BodyFamily, everyReading: boolean): DailyTableColumn<BodyMeasurementDto>[] {
	return [
		{ key: "date", header: everyReading ? "Measured" : "Date", render: (row) => (everyReading ? `${formatLocalDay(row.date)} ${timeOf(row.measuredLocal)}` : formatLocalDay(row.date)) },
		...family.columns.map((column) => ({
			key: column.key,
			header: column.header,
			unit: column.unit,
			value: (row: BodyMeasurementDto) => row[column.key],
			numeric: true,
			render: (row: BodyMeasurementDto) => <Value value={row[column.key]} format={column.format} />,
		})),
	];
}

interface BodyViewProps {
	/** The tab id from the URL; an unknown one shows the scale. */
	family: string;
	onFamilyChange: (id: string) => void;
	readings: readonly BodyMeasurementDto[];
	/** Shown alone under the tabs when the range holds no reading of the selected kind. */
	emptyNotice?: ReactNode;
	/** The Settings targets the scale charts draw; nothing drawn when they are not known. */
	targets?: BodyTargets;
	/** The goal verdict as of the range end; the card is drawn on the Scale tab only while it is known. */
	goal?: BodyGoalDto;
	/** The failure of the goal read, when it failed; the card is replaced by its alert line. */
	goalError?: Error | null;
}

/** The scale and tape tabs: charts of every reading and a daily table, as the API returned them. */
export function BodyView({ family: familyId, onFamilyChange, readings, emptyNotice, targets = noTargets, goal, goalError }: BodyViewProps) {
	const family = bodyFamilyFor(familyId);
	const ofKind = readings.filter((reading) => reading.kind === family.kind);

	return (
		<div className="flex flex-col gap-4">
			<FamilyTabs label="Body measurements" tabs={tabs} value={family.id} onChange={onFamilyChange} />
			{ofKind.length === 0 ? emptyNotice : <BodyReadings family={family} ofKind={ofKind} targets={targets} goal={goal} goalError={goalError} />}
		</div>
	);
}

function BodyReadings({ family, ofKind, targets, goal, goalError }: { family: BodyFamily; ofKind: readonly BodyMeasurementDto[]; targets: BodyTargets; goal?: BodyGoalDto; goalError?: Error | null }) {
	const [lastOnly, setLastOnly] = useState(true);
	const [showCharts, setShowCharts] = useState(false);
	const rows = lastOnly ? lastPerDate(ofKind) : ofKind;

	const full = family.charts.filter((chart) => chart.compact !== true);
	const sparseTape = family.kind === "tape" && ofKind.length <= SPARSE_TAPE_READINGS;
	const table = sparseTape && !showCharts;
	const compact = family.charts.filter((chart) => chart.compact === true);

	return (
		<>
			{family.kind === "scale" && (
				<>
					<GoalCard goal={goal} error={goalError} />
					<ChangeStrip readings={ofKind} />
				</>
			)}
			{sparseTape && (
				<label className="flex h-11 items-center gap-2 text-sm">
					<input type="checkbox" className="accent-[var(--brand)]" checked={showCharts} onChange={(event) => setShowCharts(event.target.checked)} />
					Show charts
				</label>
			)}
			{table && <TapeChange readings={ofKind} />}
			{!table && full.length > 0 && <div className="grid gap-4">{charts(full, ofKind, targets)}</div>}
			{!table && compact.length > 0 && <div className="grid gap-4 lg:grid-cols-3">{charts(compact, ofKind, targets)}</div>}
			<label className="flex h-11 items-center gap-2 text-sm">
				<input type="checkbox" className="accent-[var(--brand)]" checked={lastOnly} onChange={(event) => setLastOnly(event.target.checked)} />
				Last reading of the day
			</label>
			<DailyTable label="Daily body measurements" columns={columnsOf(family, !lastOnly)} rows={rows} rowKey={(row) => `${row.measuredLocal}-${row.seq}`} />
		</>
	);
}
