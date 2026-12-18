import type { ReactNode } from "react";
import type { SummaryResponse, TrainingCalendarDayDto, Vo2RangeDto } from "../api/types";
import { Value } from "../components/Value";
import { formatDecimal, formatKm, formatSigned, plural } from "../format/number";
import { formatDayYear, formatDurationHm, formatShortDay } from "../format/time";

function Card({ name, children }: { name: string; children: ReactNode }) {
	return (
		<div role="group" aria-label={name} className="border-hairline bg-surface rounded-lg border p-3 sm:p-4">
			<h3 className="text-muted text-sm">{name}</h3>
			{children}
		</div>
	);
}

function Big({ children }: { children: ReactNode }) {
	return <p className="mt-1 text-xl font-semibold tabular-nums sm:text-2xl">{children}</p>;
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

/** A week type as its badge word: `deload` reads `Deload`. */
function weekLabel(weekType: TrainingCalendarDayDto["weekType"]): string {
	return weekType.charAt(0).toUpperCase() + weekType.slice(1);
}

/** Where the range's last day sits in the training block calendar: the block, its week and role, and the re-test countdown. */
function TrainingBlockCard({ calendar }: { calendar: TrainingCalendarDayDto }) {
	return (
		<Card name="Training block">
			<Big>{calendar.blockName}</Big>
			<Sub>
				Week {calendar.weekNumber} · <span className="bg-surface-muted text-secondary rounded px-1.5 py-0.5 text-xs font-medium">{weekLabel(calendar.weekType)}</span>
			</Sub>
			{calendar.retestDate !== null && (
				<Sub>
					Re-test {formatDayYear(calendar.retestDate)}
					{calendar.daysUntilRetest !== null && (calendar.daysUntilRetest === 0 ? " · today" : ` · ${plural(calendar.daysUntilRetest, "day", "days")} left`)}
				</Sub>
			)}
		</Card>
	);
}

function Strip({ id, label, grid, children }: { id: string; label: string; grid: string; children: ReactNode }) {
	return (
		<section aria-labelledby={id}>
			<h2 id={id} className="text-muted mb-2 text-xs font-medium tracking-wide uppercase">
				{label}
			</h2>
			<div className={`grid grid-cols-2 gap-3 sm:grid-cols-3 sm:gap-4 ${grid}`}>{children}</div>
		</section>
	);
}

/** The executive key numbers of the range, straight from the API: nothing is averaged or summed here. */
export function SummaryCardsView({ summary }: { summary: SummaryResponse }) {
	// Tailwind needs the class names whole, so the Training grid's column count is spelled out per card count.
	const trainingGrid = 3 + (summary.swimSessions > 0 ? 1 : 0) + (summary.trainingCalendar !== null ? 1 : 0);
	return (
		<div className="flex flex-col gap-4">
			<p className="text-muted text-sm tabular-nums">
				Data on {summary.daysWithData} of {summary.days} days
			</p>
			<Strip id="summary-recovery" label="Recovery" grid="xl:grid-cols-6">
				<Vo2Card vo2={summary.vo2Max} />
				<Average name="Avg HRV" value={summary.hrvLastNightMsAvg} suffix=" ms" />
				<Average name="Avg RHR" value={summary.restingHrBpmAvg} suffix=" bpm" />
				<Average name="Avg Sleep Score" value={summary.sleepScoreAvg} suffix=" / 100" />
				<Average name="Avg Readiness" value={summary.readinessScoreAvg} suffix=" / 100" />
				<Average name="Avg Stress" value={summary.stressAvg} suffix="" />
			</Strip>
			<Strip id="summary-training" label="Training" grid={trainingGrid === 5 ? "xl:grid-cols-5" : trainingGrid === 4 ? "xl:grid-cols-4" : "xl:grid-cols-3"}>
				{summary.trainingCalendar !== null && <TrainingBlockCard calendar={summary.trainingCalendar} />}
				<Card name="Running">
					<Big>{formatKm(summary.runDistanceKm)}</Big>
					<Sub>
						{plural(summary.runSessions, "run", "runs")} · {formatDurationHm(summary.runTimeS)}
					</Sub>
				</Card>
				<Card name="Strength">
					<Big>{plural(summary.strengthSessions, "session", "sessions")}</Big>
				</Card>
				{summary.swimSessions > 0 && (
					<Card name="Swimming">
						<Big>{plural(summary.swimSessions, "session", "sessions")}</Big>
					</Card>
				)}
				<Card name="Total Load">
					<Big>{formatDecimal(summary.totalLoad)}</Big>
				</Card>
			</Strip>
		</div>
	);
}
