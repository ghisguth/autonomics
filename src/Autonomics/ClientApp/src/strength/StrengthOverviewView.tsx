import type { ReactNode } from "react";
import type { StrengthResponse } from "../api/types";
import { Value } from "../components/Value";
import { formatDecimal, formatWhole, plural } from "../format/number";
import { routineAnchor } from "./routineAnchor";

function Card({ name, children }: { name: string; children: ReactNode }) {
	return (
		<div role="group" aria-label={name} className="border-hairline bg-surface rounded-lg border p-4">
			<h3 className="text-muted text-sm">{name}</h3>
			{children}
		</div>
	);
}

function Big({ children }: { children: ReactNode }) {
	return <p className="mt-1 text-2xl font-semibold tabular-nums">{children}</p>;
}

/** The range at a glance: how many sessions against the plan, how often, how much weight moved and in which routines. */
export function StrengthOverviewView({ data }: { data: StrengthResponse }) {
	const planned = data.plannedSessionsPerWeek > 0;
	if (data.sessions === 0) {
		return (
			<p className="border-hairline bg-surface text-muted rounded-lg border p-6 text-sm">
				No strength sessions in this range
				{planned ? ` — of ${formatDecimal(data.plannedSessions)} planned (${formatDecimal(data.compliancePercent ?? 0)}%)` : ""}
			</p>
		);
	}

	return (
		<div className="flex flex-col gap-4">
			<div className="grid grid-cols-2 gap-4 xl:grid-cols-4">
				<Card name="Sessions">
					<Big>{data.sessions}</Big>
					<p className="text-muted mt-1 text-xs tabular-nums">
						{planned ? `of ${formatDecimal(data.plannedSessions)} planned (${formatDecimal(data.compliancePercent ?? 0)}%) · ` : ""}over {plural(data.spanDays, "day", "days")}
					</p>
				</Card>
				<Card name="Cadence">
					<Big>
						<Value value={data.sessionsPerWeek} format={(v) => `${formatDecimal(v)} /wk`} />
					</Big>
					{planned && <p className="text-muted mt-1 text-xs tabular-nums">target {data.plannedSessionsPerWeek} /wk</p>}
				</Card>
				<Card name="Sets per week">
					<Big>
						<Value value={data.setsPerWeek} format={(v) => `${formatDecimal(v)} /wk`} />
					</Big>
				</Card>
				<Card name="Work time">
					<Big>
						<Value value={data.workMinutesPerWeek} format={(v) => `${formatWhole(v)} min/wk`} />
					</Big>
				</Card>
			</div>
			<nav aria-label="Routines" className="flex flex-wrap gap-2">
				{data.routines.map((routine, index) => (
					<a
						key={routine.routine}
						href={`#${routineAnchor(index)}`}
						className="border-hairline-strong bg-surface text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex min-h-11 items-center rounded-full border px-4 text-sm font-medium tabular-nums outline-none focus-visible:outline-2"
					>
						{routine.routine} ×{routine.sessions.length}
					</a>
				))}
			</nav>
		</div>
	);
}
