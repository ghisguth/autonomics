import type { ReactNode } from "react";
import type { WeeklyRollupDto } from "../api/types";
import { TimeSeriesChart } from "../components/charts/TimeSeriesChart";
import { formatDecimal, formatKm, formatWhole } from "../format/number";
import { formatDayRange, formatDurationHm } from "../format/time";
import { Value } from "./Value";
import { weeklyCharts } from "./weeklyCharts";

const ZEBRA_ABOVE_WEEKS = 10;
const headings = ["Week (Mon)", "VO2 Max", "Avg HRV (ms)", "Avg RHR (bpm)", "Avg Sleep", "Avg Readiness", "Avg Stress", "Run", "Strength", "Swim", "Total Load", "Weight (kg)"];

function isEmpty(week: WeeklyRollupDto): boolean {
	const t = week.training;
	return week.daysWithData === 0 && t.runSessions === 0 && t.strengthSessions === 0 && t.swimSessions === 0;
}

function Sub({ children }: { children: ReactNode }) {
	return (
		<>
			{" "}
			<span className="text-muted block text-xs">{children}</span>
		</>
	);
}

const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`;

function Row({ week, zebra }: { week: WeeklyRollupDto; zebra: boolean }) {
	const { wellness: w, training: t, body: b } = week;
	return (
		<tr className={`border-hairline border-t ${zebra ? "even:bg-surface-muted" : ""}`}>
			<td className="px-3 py-2 text-left whitespace-nowrap">
				{week.weekStart}
				{week.days < 7 && <Sub>{`clipped ${formatDayRange(week.from, week.to)} · ${week.days}d`}</Sub>}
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
			<Cell>{formatWhole(t.strengthSessions)}</Cell>
			<Cell>
				{formatWhole(t.swimDistanceM)} m<Sub>{plural(t.swimSessions, "swim", "swims")}</Sub>
			</Cell>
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

/** The weekly trend charts and the Monday-to-Sunday rollups table, as the API computed them. */
export function WeeklyRollupsView({ weeks }: { weeks: readonly WeeklyRollupDto[] }) {
	if (weeks.length === 0 || weeks.every(isEmpty)) {
		return <p className="border-hairline bg-surface text-muted rounded-lg border p-6 text-sm">No weekly data in this range</p>;
	}

	const zebra = weeks.length > ZEBRA_ABOVE_WEEKS;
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
							{headings.map((heading, index) => (
								<th key={heading} scope="col" className={`bg-surface text-muted sticky top-0 px-3 py-2 font-medium whitespace-nowrap ${index === 0 ? "text-left" : "text-right"}`}>
									{heading}
								</th>
							))}
						</tr>
					</thead>
					<tbody>
						{weeks.map((week) => (
							<Row key={week.weekStart} week={week} zebra={zebra} />
						))}
					</tbody>
				</table>
			</div>
		</div>
	);
}
