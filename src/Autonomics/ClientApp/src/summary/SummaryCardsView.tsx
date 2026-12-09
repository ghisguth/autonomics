import type { ReactNode } from "react";
import type { SummaryResponse, Vo2RangeDto } from "../api/types";
import { Value } from "../components/Value";
import { formatDecimal, formatKm, formatSigned, plural } from "../format/number";
import { formatDurationHm, formatShortDay } from "../format/time";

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

function Sub({ children }: { children: ReactNode }) {
	return <p className="text-muted mt-1 text-xs tabular-nums">{children}</p>;
}

/** The colour of a change from the value as shown: one that rounds to zero is neutral. */
function changeTone(change: number): string {
	const shown = Number(formatDecimal(change));
	return shown > 0 ? "text-good" : shown < 0 ? "text-bad" : "text-muted";
}

function Vo2Card({ vo2 }: { vo2: Vo2RangeDto }) {
	return (
		<Card name="VO2 Max">
			<Big>
				<Value value={vo2.first} format={formatDecimal} />
				{vo2.first !== null && vo2.latest !== null && " → "}
				{vo2.latest !== null && <Value value={vo2.latest} format={formatDecimal} />}
			</Big>
			{vo2.firstDate !== null && vo2.latestDate !== null && (
				<Sub>
					{formatShortDay(vo2.firstDate)} → {formatShortDay(vo2.latestDate)}
				</Sub>
			)}
			{vo2.change !== null && (
				<Sub>
					<span className={`font-medium ${changeTone(vo2.change)}`}>{formatSigned(vo2.change)}</span>
				</Sub>
			)}
		</Card>
	);
}

function Average({ name, value, suffix }: { name: string; value: number | null; suffix: string }) {
	return (
		<Card name={name}>
			<Big>
				<Value value={value} format={(v) => `${formatDecimal(v)}${suffix}`} />
			</Big>
		</Card>
	);
}

/** The executive key numbers of the range, straight from the API: nothing is averaged or summed here. */
export function SummaryCardsView({ summary }: { summary: SummaryResponse }) {
	return (
		<div>
			<p className="text-muted mb-3 text-sm tabular-nums">
				Data on {summary.daysWithData} of {summary.days} days
			</p>
			<div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
				<Vo2Card vo2={summary.vo2Max} />
				<Average name="Avg HRV" value={summary.hrvLastNightMsAvg} suffix=" ms" />
				<Average name="Avg RHR" value={summary.restingHrBpmAvg} suffix=" bpm" />
				<Average name="Avg Sleep Score" value={summary.sleepScoreAvg} suffix=" / 100" />
				<Average name="Avg Readiness" value={summary.readinessScoreAvg} suffix=" / 100" />
				<Average name="Avg Stress" value={summary.stressAvg} suffix="" />
				<Card name="Running">
					<Big>{formatKm(summary.runDistanceKm)}</Big>
					<Sub>
						{plural(summary.runSessions, "run", "runs")} · {formatDurationHm(summary.runTimeS)}
					</Sub>
				</Card>
				<Card name="Strength">
					<Big>{plural(summary.strengthSessions, "session", "sessions")}</Big>
				</Card>
				<Card name="Swimming">
					<Big>{plural(summary.swimSessions, "session", "sessions")}</Big>
				</Card>
				<Card name="Total Load">
					<Big>{formatDecimal(summary.totalLoad)}</Big>
				</Card>
			</div>
		</div>
	);
}
