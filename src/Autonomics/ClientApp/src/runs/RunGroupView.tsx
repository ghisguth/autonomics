import { ArrowLeftRight, CircleHelp, Turtle, TrendingDown, TrendingUp, type LucideIcon } from "lucide-react";
import { useId } from "react";
import type { RunComparisonBasis, RunComparisonDeltaDto, RunComparisonSessionDto, RunComparisonVerdict, RunWorkoutGroupDto, WorkoutType } from "../api/types";
import { Value } from "../components/Value";
import { formatDecimal, formatKm, formatSigned, plural } from "../format/number";
import { formatClock, formatDayRange, formatPace, formatShortDay } from "../format/time";

const ZEBRA_ABOVE_SESSIONS = 10;
const notRecorded = "Not recorded";

const workoutLabels: Record<WorkoutType, string> = {
	threshold: "Threshold",
	intervals: "Intervals",
	vo2max: "VO2 max",
	sprint: "Sprint",
	longZ2: "Long run Z2",
	baseRecovery: "Base / recovery",
	trail: "Trail",
	other: "Other",
};

const basisLines: Record<RunComparisonBasis, string> = {
	peak: "Judged on the peak: fastest 1 km at max HR. Session-average pace and HR are context only (easy running pads them).",
	steadyState: "Judged on steady-state pace, HR and respiration.",
};

const verdicts: Record<RunComparisonVerdict, { label: string; tone: string; Icon: LucideIcon }> = {
	improving: { label: "Improving", tone: "text-good", Icon: TrendingUp },
	regressing: { label: "Regressing", tone: "text-bad", Icon: TrendingDown },
	mixed: { label: "Mixed signal", tone: "text-caution", Icon: ArrowLeftRight },
	easierAtSlowerPace: { label: "Easier at a slower pace", tone: "text-secondary", Icon: Turtle },
	insufficientData: { label: "Not enough data", tone: "text-muted", Icon: CircleHelp },
};

type DeltaKey = Exclude<keyof RunComparisonDeltaDto, "windowSize" | "firstFrom" | "firstTo" | "lastFrom" | "lastTo">;

interface DeltaMetric {
	key: DeltaKey;
	label: string;
	unit: string;
	digits: number;
	/** Which way is better. */
	better: "lower" | "higher";
	/** The basis that judges on this metric, so it is the only one that colours it. */
	basis: RunComparisonBasis | null;
}

const deltaMetrics: readonly DeltaMetric[] = [
	{ key: "fastest1kS", label: "Fastest 1 km", unit: " s", digits: 1, better: "lower", basis: "peak" },
	{ key: "fastest5kS", label: "Fastest 5 km", unit: " s", digits: 1, better: "lower", basis: "peak" },
	{ key: "maxHrBpm", label: "Max HR", unit: " bpm", digits: 1, better: "lower", basis: "peak" },
	{ key: "avgPaceSPerKm", label: "Avg pace", unit: " s/km", digits: 1, better: "lower", basis: "steadyState" },
	{ key: "avgHrBpm", label: "Avg HR", unit: " bpm", digits: 1, better: "lower", basis: "steadyState" },
	{ key: "avgRespiration", label: "Respiration", unit: " brpm", digits: 1, better: "lower", basis: "steadyState" },
	{ key: "avgPowerW", label: "Avg power", unit: " W", digits: 1, better: "higher", basis: "steadyState" },
	{ key: "wPerBpm", label: "W/bpm", unit: "", digits: 2, better: "higher", basis: "steadyState" },
	{ key: "z4Min", label: "Z4 time", unit: " min", digits: 1, better: "higher", basis: null },
	{ key: "trainingLoad", label: "Load", unit: "", digits: 1, better: "higher", basis: null },
];

/** The colour of a change: by direction for the basis metrics, from the value as shown (a zero is neutral); neutral for the rest. */
function deltaTone(metric: DeltaMetric, value: number, basis: RunComparisonBasis): string {
	const shown = Number(formatDecimal(value, metric.digits));
	if (metric.basis !== basis || shown === 0) {
		return "text-secondary";
	}

	return shown > 0 === (metric.better === "higher") ? "text-good" : "text-bad";
}

function ChangeStrip({ deltas, basis, sessionCount }: { deltas: RunComparisonDeltaDto; basis: RunComparisonBasis; sessionCount: number }) {
	return (
		<div className="flex flex-col gap-2">
			<p className="text-muted text-xs">
				<span>{`first ${deltas.windowSize} vs last ${deltas.windowSize} of ${sessionCount}`}</span> · <span>{`${formatDayRange(deltas.firstFrom, deltas.firstTo)} → ${formatDayRange(deltas.lastFrom, deltas.lastTo)}`}</span>
			</p>
			<div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5">
				{deltaMetrics.map((metric) => {
					const value = deltas[metric.key];
					return (
						<div key={metric.key} role="group" aria-label={metric.label} className="border-hairline bg-surface rounded-lg border px-3 py-2">
							<div className="text-muted text-xs">{metric.label}</div>
							<div className={`text-base font-medium tabular-nums ${value === null ? "text-muted" : deltaTone(metric, value, basis)}`}>
								<Value value={value} format={(v) => `${formatSigned(v, metric.digits)}${metric.unit}`} missing="No value in a window" />
							</div>
						</div>
					);
				})}
			</div>
		</div>
	);
}

interface Column {
	heading: string;
	/** The basis that judges on this column, if any. */
	basis: RunComparisonBasis | null;
	/** Shown only as context when its basis is peak. */
	peakContext?: boolean;
	cell: (session: RunComparisonSessionDto) => React.ReactNode;
}

const num = (value: number | null, format: (v: number) => string) => <Value value={value} format={format} missing={notRecorded} />;

const columns: readonly Column[] = [
	{ heading: "Distance", basis: null, cell: (s) => num(s.distanceKm, (v) => formatKm(v, 2)) },
	{ heading: "Duration", basis: null, cell: (s) => num(s.durationS, formatClock) },
	{ heading: "Avg pace", basis: "steadyState", peakContext: true, cell: (s) => num(s.avgPaceSPerKm, formatPace) },
	{ heading: "Fast 1 km", basis: "peak", cell: (s) => num(s.fastest1kS, formatClock) },
	{ heading: "Fast 5 km", basis: "peak", cell: (s) => num(s.fastest5kS, formatClock) },
	{ heading: "Avg HR", basis: "steadyState", peakContext: true, cell: (s) => num(s.avgHrBpm, formatDecimal) },
	{ heading: "Max HR", basis: "peak", cell: (s) => num(s.maxHrBpm, formatDecimal) },
	{ heading: "Z4 min", basis: null, cell: (s) => num(s.z4Min, formatDecimal) },
	{ heading: "Resp", basis: "steadyState", cell: (s) => num(s.avgRespiration, formatDecimal) },
	{ heading: "Avg power", basis: "steadyState", cell: (s) => num(s.avgPowerW, formatDecimal) },
	{ heading: "W/bpm", basis: "steadyState", cell: (s) => num(s.wPerBpm, (v) => formatDecimal(v, 2)) },
	{ heading: "Decoupling", basis: null, cell: (s) => num(s.decouplingPercent, (v) => `${formatDecimal(v)}%`) },
	{ heading: "Load", basis: null, cell: (s) => num(s.trainingLoad, formatDecimal) },
];

function headerClass(column: Column, basis: RunComparisonBasis): string {
	if (column.basis === basis) {
		return "text-primary";
	}

	return basis === "peak" && column.peakContext ? "text-muted" : "text-secondary";
}

function SessionRow({ session, zebra }: { session: RunComparisonSessionDto; zebra: boolean }) {
	const marker = session.hrSource === "strap" ? null : session.hrSource === "optical" ? "optical HR" : "HR source unknown";
	return (
		<tr className={`border-hairline border-t ${zebra ? "even:bg-surface-muted" : ""}`}>
			<td className="px-3 py-2 text-left whitespace-nowrap">
				{formatShortDay(session.date)}
				{session.workoutRule !== null && <span className="text-muted block text-xs">{session.workoutRule}</span>}
				{marker !== null && <span className="text-caution block text-xs">{marker}</span>}
			</td>
			{columns.map((column) => (
				<td key={column.heading} className="px-3 py-2 text-right whitespace-nowrap tabular-nums">
					{column.cell(session)}
				</td>
			))}
		</tr>
	);
}

function SessionTable({ label, basis, sessions }: { label: string; basis: RunComparisonBasis; sessions: readonly RunComparisonSessionDto[] }) {
	const zebra = sessions.length > ZEBRA_ABOVE_SESSIONS;
	return (
		<div className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
			<table aria-label={`${label} sessions`} className="w-full text-sm">
				<thead>
					<tr>
						<th scope="col" className="bg-surface text-secondary sticky top-0 px-3 py-2 text-left font-medium whitespace-nowrap">
							Date
						</th>
						{columns.map((column) => (
							<th
								key={column.heading}
								scope="col"
								title={basis === "peak" && column.peakContext ? "Context only: the session average is padded by easy running" : undefined}
								className={`bg-surface sticky top-0 px-3 py-2 text-right font-medium whitespace-nowrap ${headerClass(column, basis)}`}
							>
								{column.heading}
							</th>
						))}
					</tr>
				</thead>
				<tbody>
					{sessions.map((session) => (
						<SessionRow key={session.activityId} session={session} zebra={zebra} />
					))}
				</tbody>
			</table>
		</div>
	);
}

function noSummary(group: RunWorkoutGroupDto): string {
	if (group.sessions.length === 1) {
		return "One session: nothing to compare yet";
	}

	return group.basis === "peak" ? "No peak data in a comparison window" : "No pace data in a comparison window";
}

/** One workout type: its verdict as the API judged it, the first-to-latest change and the session table. */
export function RunGroupView({ group }: { group: RunWorkoutGroupDto }) {
	const headingId = useId();
	const label = workoutLabels[group.workoutType];
	const { label: verdictLabel, tone, Icon } = verdicts[group.verdict];
	return (
		<section aria-labelledby={headingId} className="flex flex-col gap-3">
			<h2 id={headingId} className="text-lg font-semibold">
				{label} <span className="text-muted text-sm font-normal">{plural(group.sessions.length, "session", "sessions")}</span>
			</h2>
			<p className="text-muted text-xs">{basisLines[group.basis]}</p>
			<p className="flex flex-wrap items-center gap-2 text-sm">
				<span className={`inline-flex items-center gap-1 font-medium ${tone}`}>
					<Icon aria-hidden="true" className="h-4 w-4" />
					{verdictLabel}
				</span>
				<span className="text-secondary">{group.verdictSummary ?? noSummary(group)}</span>
			</p>
			{group.deltas !== null && <ChangeStrip deltas={group.deltas} basis={group.basis} sessionCount={group.sessions.length} />}
			<SessionTable label={label} basis={group.basis} sessions={group.sessions} />
		</section>
	);
}
