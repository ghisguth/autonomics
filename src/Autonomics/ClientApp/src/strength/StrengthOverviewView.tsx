import type { ReactNode } from "react";
import type { StrengthResponse } from "../api/types";
import { Value } from "../components/Value";
import { formatDecimal, formatKg, plural } from "../format/number";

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

/** The range at a glance: how many sessions, how often, how much weight moved and in which routines. */
export function StrengthOverviewView({ data }: { data: StrengthResponse }) {
	if (data.sessions === 0) {
		return <p className="border-hairline bg-surface text-muted rounded-lg border p-6 text-sm">No strength sessions in this range</p>;
	}

	return (
		<div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
			<Card name="Sessions">
				<Big>{data.sessions}</Big>
				<p className="text-muted mt-1 text-xs tabular-nums">over {plural(data.spanDays, "day", "days")}</p>
			</Card>
			<Card name="Cadence">
				<Big>
					<Value value={data.sessionsPerWeek} format={(v) => `${formatDecimal(v)} /wk`} />
				</Big>
			</Card>
			<Card name="Total tonnage">
				<Big>
					<Value value={data.totalTonnageKg} format={formatKg} missing="No weighted sets" />
				</Big>
			</Card>
			<Card name="Routines">
				<p className="mt-1 text-sm font-medium tabular-nums">{data.routines.map((routine) => `${routine.routine} ×${routine.sessions.length}`).join(", ")}</p>
			</Card>
		</div>
	);
}
