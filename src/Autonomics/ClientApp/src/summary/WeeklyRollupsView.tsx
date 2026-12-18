import type { ReactNode } from "react";
import type { WeeklyRollupDto } from "../api/types";
import { TimeSeriesChart } from "../components/charts/TimeSeriesChart";
import { formatDecimal, formatKm, formatWhole, plural } from "../format/number";
import { formatDurationHm } from "../format/time";
import { Value } from "../components/Value";
import { ZEBRA_ABOVE_ROWS } from "../components/zebra";
import { clippedLabel, isEmpty, weeklyCharts } from "./weeklyCharts";

const swimHeading = "Swim";
const headings = ["Week (Mon)", "VO2 Max", "Avg HRV (ms)", "Avg RHR (bpm)", "Avg Sleep", "Avg Readiness", "Avg Stress", "Run", "Strength", "Template", swimHeading, "Total Load", "Weight (kg)"];

function Sub({ children }: { children: ReactNode }) {
	return (
		<>
			{" "}
			<span className="text-muted block text-xs">{children}</span>
		</>
	);
}

function Row({ week, zebra, swim }: { week: WeeklyRollupDto; zebra: boolean; swim: boolean }) {
	const { wellness: w, training: t, body: b } = week;
	return (
		<tr className={`border-hairline border-t ${zebra ? "even:bg-surface-muted" : ""}`}>
			<td className="px-3 py-2 text-left whitespace-nowrap">
				{week.weekStart}
				{week.days < 7 && <Sub>{clippedLabel(week)}</Sub>}
			</td>
			<Cell>
				<Value value={w.vo2Max} format={formatDecimal} />
			</Cell>
			<Cell>
				<Value value={w.hrvLastNightMs} format={formatDecimal} />
			</Cell>
			<Cell>
				<Value value={w.restingHrBpm} format={formatDecimal} />
			</Cell>
			<Cell>
				<Value value={w.sleepScore} format={formatDecimal} />
				{w.sleepS !== null && <Sub>{`total ${formatDurationHm(w.sleepS)}`}</Sub>}
			</Cell>
			<Cell>
				<Value value={w.readinessScore} format={formatDecimal} />
			</Cell>
			<Cell>
				<Value value={w.stressAvg} format={formatDecimal} />
			</Cell>
			<Cell>
				{formatKm(t.runDistanceKm)}
				<Sub>{plural(t.runSessions, "run", "runs")}</Sub>
			</Cell>
			<Cell>
				{formatWhole(t.strengthSessions)}
				{week.adherence !== null && week.adherence.plannedStrengthSessions > 0 && ` / ${week.adherence.plannedStrengthSessions}`}
			</Cell>
			<Template week={week} />
			{swim && (
				<Cell>
					{formatWhole(t.swimDistanceM)} m<Sub>{plural(t.swimSessions, "swim", "swims")}</Sub>
				</Cell>
			)}
			<Cell>{formatDecimal(t.totalLoad)}</Cell>
			<Cell>
				<Value value={b.weightKg} format={(v) => `${formatDecimal(v)} kg`} />
			</Cell>
		</tr>
	);
}

function Cell({ children }: { children: ReactNode }) {
	return <td className="px-3 py-2 text-right whitespace-nowrap tabular-nums">{children}</td>;
}

/** The week against the weekly template: the slots met of the plan, and under it the quality, long and strength counts; a clipped or current week is in progress, never a miss. */
function Template({ week }: { week: WeeklyRollupDto }) {
	const a = week.adherence;
	if (a === null) {
		return <Cell>in progress</Cell>;
	}

	const overZ2 = a.longRuns - a.compliantLongRuns;
	return (
		<Cell>
			{a.slotsMet}/{a.slotsTotal}
			<Sub>{`Q ${a.qualityRuns}/${a.plannedQualityRuns} · L ${a.compliantLongRuns}/${a.longRuns}${overZ2 > 0 ? ` (+${overZ2} over Z2)` : ""} · S ${a.strengthSessions}/${a.plannedStrengthMin}`}</Sub>
		</Cell>
	);
}

/** The weekly trend charts and the Monday-to-Sunday rollups table, as the API computed them. */
export function WeeklyRollupsView({ weeks }: { weeks: readonly WeeklyRollupDto[] }) {
	if (weeks.length === 0 || weeks.every(isEmpty)) {
		return <p className="border-hairline bg-surface text-muted rounded-lg border p-6 text-sm">No weekly data in this range</p>;
	}

	const zebra = weeks.length > ZEBRA_ABOVE_ROWS;
	const swim = weeks.some((week) => week.training.swimSessions > 0);
	const shown = swim ? headings : headings.filter((heading) => heading !== swimHeading);
	return (
		<div className="flex flex-col gap-4">
			<div className="grid gap-4 lg:grid-cols-2">
				{weeklyCharts(weeks).map((chart) => (
					<TimeSeriesChart key={chart.title} {...chart} />
				))}
			</div>
			<div className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
				<table aria-label="Weekly rollups" className="w-full text-sm">
					<thead>
						<tr>
							{shown.map((heading, index) => (
								<th key={heading} scope="col" className={`bg-surface text-muted px-3 py-2 font-medium whitespace-nowrap ${index === 0 ? "text-left" : "text-right"}`}>
									{heading}
								</th>
							))}
						</tr>
					</thead>
					<tbody>
						{[...weeks].reverse().map((week) => (
							<Row key={week.weekStart} week={week} zebra={zebra} swim={swim} />
						))}
					</tbody>
				</table>
			</div>
		</div>
	);
}
