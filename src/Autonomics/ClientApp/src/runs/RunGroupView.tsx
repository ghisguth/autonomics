import { AlertTriangle, Info } from "lucide-react";
import { useEffect, useId, useRef, useState } from "react";
import { Link } from "react-router";
import type { RunComparisonBasis, RunComparisonDeltaDto, RunComparisonSessionDto, RunWorkoutGroupDto } from "../api/types";
import { dateButton, inlineLink } from "../components/linkStyles";
import { Value } from "../components/Value";
import { ZEBRA_ABOVE_ROWS } from "../components/zebra";
import { formatDecimal, formatKm, formatSigned, plural } from "../format/number";
import { formatClock, formatDayRange, formatPace, formatShortDay } from "../format/time";
import { sectionId, verdicts, workoutLabels } from "./verdicts";

const notRecorded = "Not recorded";
const noRule = "No rule matched";

const basisLines: Record<RunComparisonBasis, string> = {
	peak: "Judged on the peak: fastest 1 km at max HR. Session-average pace and HR are context only (easy running pads them).",
	steadyState: "Judged on steady-state pace, HR and respiration.",
	heartRate: "Compared on heart rate only: treadmill pace comes from the foot pod and never enters a verdict.",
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
	/** Decides the verdict of its basis (the rest is context); see ANALYTICS.md, runs verdict rules. */
	judged: boolean;
	/** A pace figure the heart-rate basis (the treadmill) hides: foot-pod pace never enters a comparison. */
	paceOnly?: boolean;
}

const deltaMetrics: readonly DeltaMetric[] = [
	{ key: "fastest1kS", label: "Fastest 1 km", unit: " s", digits: 1, better: "lower", basis: "peak", judged: true, paceOnly: true },
	{ key: "fastest5kS", label: "Fastest 5 km", unit: " s", digits: 1, better: "lower", basis: "peak", judged: false, paceOnly: true },
	{ key: "maxHrBpm", label: "Max HR", unit: " bpm", digits: 1, better: "lower", basis: "peak", judged: true },
	{ key: "avgPaceSPerKm", label: "Avg pace", unit: " s/km", digits: 1, better: "lower", basis: "steadyState", judged: true, paceOnly: true },
	{ key: "avgHrBpm", label: "Avg HR", unit: " bpm", digits: 1, better: "lower", basis: "steadyState", judged: true },
	{ key: "avgRespiration", label: "Respiration", unit: " brpm", digits: 1, better: "lower", basis: "steadyState", judged: true },
	{ key: "avgPowerW", label: "Avg power", unit: " W", digits: 1, better: "higher", basis: "steadyState", judged: false },
	{ key: "wPerBpm", label: "W/bpm", unit: "", digits: 2, better: "higher", basis: "steadyState", judged: false },
	{ key: "z4Min", label: "Z4 time", unit: " min", digits: 1, better: "higher", basis: null, judged: false },
	{ key: "trainingLoad", label: "Load", unit: "", digits: 1, better: "higher", basis: null, judged: false },
];

/** The colour of a change: by direction for the basis metrics, from the value as shown (a zero is neutral); neutral for the rest. */
function deltaTone(metric: DeltaMetric, value: number, basis: RunComparisonBasis): string {
	const shown = Number(formatDecimal(value, metric.digits));
	if (metric.basis !== basis || shown === 0) {
		return "text-secondary";
	}

	return shown > 0 === (metric.better === "higher") ? "text-good" : "text-bad";
}

/** Whether a metric is one the group's verdict is decided on (ANALYTICS.md, runs verdict rules). */
function isJudged(metric: DeltaMetric, basis: RunComparisonBasis): boolean {
	return metric.judged && metric.basis === basis;
}

function DeltaItem({ metric, deltas, basis, strong }: { metric: DeltaMetric; deltas: RunComparisonDeltaDto; basis: RunComparisonBasis; strong: boolean }) {
	const value = deltas[metric.key];
	return (
		<div role="group" aria-label={metric.label} className="flex items-baseline gap-1.5 whitespace-nowrap">
			<span className="text-muted text-xs">{metric.label}</span>
			<span className={`tabular-nums ${strong ? "font-semibold" : "font-medium"} ${value === null ? "text-muted" : deltaTone(metric, value, basis)}`}>
				<Value value={value} format={(v) => `${formatSigned(v, metric.digits)}${metric.unit}`} missing="No value in a window" />
			</span>
		</div>
	);
}

function Changes({ deltas, basis, sessionCount }: { deltas: RunComparisonDeltaDto; basis: RunComparisonBasis; sessionCount: number }) {
	const shown = deltaMetrics.filter((metric) => shownByBasis(metric.paceOnly === true, basis));
	const judged = shown.filter((metric) => isJudged(metric, basis));
	const rest = shown.filter((metric) => !isJudged(metric, basis));
	return (
		<div className="flex flex-col gap-1">
			<div className="flex flex-wrap items-baseline gap-x-4 gap-y-1 text-sm">
				<p className="text-muted text-xs">
					<span>{`first ${deltas.windowSize} vs last ${deltas.windowSize} of ${sessionCount}`}</span> · <span>{`${formatDayRange(deltas.firstFrom, deltas.firstTo)} → ${formatDayRange(deltas.lastFrom, deltas.lastTo)}`}</span>
				</p>
				{judged.map((metric) => (
					<DeltaItem key={metric.key} metric={metric} deltas={deltas} basis={basis} strong />
				))}
			</div>
			<details>
				<summary className="text-muted hover:text-primary focus-visible:outline-brand w-fit cursor-pointer text-xs outline-none focus-visible:outline-2">{`More deltas (${rest.length})`}</summary>
				<div className="flex flex-wrap gap-x-4 gap-y-1 pt-1 text-sm">
					{rest.map((metric) => (
						<DeltaItem key={metric.key} metric={metric} deltas={deltas} basis={basis} strong={false} />
					))}
				</div>
			</details>
		</div>
	);
}

interface Column {
	heading: string;
	/** The basis that judges on this column, if any. */
	basis: RunComparisonBasis | null;
	/** Shown only as context when its basis is peak. */
	peakContext?: boolean;
	/** Decides the verdict of its basis (the rest is context). */
	judged?: boolean;
	/** A pace figure the heart-rate basis (the treadmill) hides: foot-pod pace never enters a comparison. */
	paceOnly?: boolean;
	cell: (session: RunComparisonSessionDto) => React.ReactNode;
}

/** Whether a pace-only figure belongs to a basis: the treadmill's heart-rate group hides every pace. */
function shownByBasis(paceOnly: boolean, basis: RunComparisonBasis): boolean {
	return !paceOnly || basis !== "heartRate";
}

const num = (value: number | null, format: (v: number) => string) => <Value value={value} format={format} missing={notRecorded} />;

const columns: readonly Column[] = [
	{ heading: "Distance", basis: null, cell: (s) => num(s.distanceKm, (v) => formatKm(v, 2)) },
	{ heading: "Duration", basis: null, cell: (s) => num(s.durationS, formatClock) },
	{ heading: "Avg pace", basis: "steadyState", judged: true, peakContext: true, paceOnly: true, cell: (s) => num(s.avgPaceSPerKm, formatPace) },
	{ heading: "Fast 1 km", basis: "peak", judged: true, paceOnly: true, cell: (s) => num(s.fastest1kS, formatClock) },
	{ heading: "Fast 5 km", basis: "peak", paceOnly: true, cell: (s) => num(s.fastest5kS, formatClock) },
	{ heading: "Avg HR", basis: "steadyState", judged: true, peakContext: true, cell: (s) => num(s.avgHrBpm, formatDecimal) },
	{ heading: "Max HR", basis: "peak", judged: true, cell: (s) => num(s.maxHrBpm, formatDecimal) },
	{ heading: "Z4 min", basis: null, cell: (s) => num(s.z4Min, formatDecimal) },
	{ heading: "Resp", basis: "steadyState", judged: true, cell: (s) => num(s.avgRespiration, formatDecimal) },
	{ heading: "Avg power", basis: "steadyState", cell: (s) => num(s.avgPowerW, formatDecimal) },
	{ heading: "W/bpm", basis: "steadyState", cell: (s) => num(s.wPerBpm, (v) => formatDecimal(v, 2)) },
	{ heading: "Decoupling", basis: null, cell: (s) => num(s.decouplingPercent, (v) => `${formatDecimal(v)}%`) },
	{ heading: "Load", basis: null, cell: (s) => num(s.trainingLoad, formatDecimal) },
];

function isJudgedColumn(column: Column, basis: RunComparisonBasis): boolean {
	return column.judged === true && column.basis === basis;
}

function headerClass(column: Column, basis: RunComparisonBasis): string {
	if (isJudgedColumn(column, basis)) {
		return "text-primary font-semibold";
	}

	return basis === "peak" && column.peakContext ? "text-muted" : "text-secondary";
}

function SessionRow({ session, zebra, basis, showRule, onOpenActivity }: { session: RunComparisonSessionDto; zebra: boolean; basis: RunComparisonBasis; showRule: boolean; onOpenActivity: (activityId: number) => void }) {
	const marker = session.hrSourceFlagged ? "No strap on a hard run" : session.hrSource === "strap" ? null : session.hrSource === "optical" ? "optical HR" : "HR source unknown";
	const excluded = session.cadenceLockExcludedMin;
	const z2Flag = session.z2ComplianceFlag;
	return (
		<tr className={`border-hairline bg-surface border-t ${zebra ? "even:bg-surface-muted" : ""}`}>
			<td className="sticky left-0 bg-inherit px-3 py-2 text-left whitespace-nowrap">
				<button type="button" aria-label={`Details for ${formatShortDay(session.date)}`} onClick={() => onOpenActivity(session.activityId)} className={dateButton}>
					{formatShortDay(session.date)}
				</button>
				{showRule && (
					<span className="text-muted block max-w-32 truncate text-xs" title={session.workoutRule ?? noRule}>
						{session.workoutRule ?? noRule}
					</span>
				)}
				{marker !== null && (
					<span className={`text-caution block text-xs ${session.hrSourceFlagged ? "font-semibold" : ""}`}>
						{session.hrSourceFlagged && <AlertTriangle aria-hidden="true" className="mr-0.5 inline h-3 w-3" />}
						{marker}
					</span>
				)}
				{z2Flag !== null && (
					<span className="text-caution block text-xs font-semibold">
						<AlertTriangle aria-hidden="true" className="mr-0.5 inline h-3 w-3" />
						{z2Flag}
					</span>
				)}
				{excluded !== null && excluded > 0 && <span className="text-muted block text-xs">{`${formatDecimal(excluded, 1)} min cadence lock`}</span>}
			</td>
			{columns
				.filter((column) => shownByBasis(column.paceOnly === true, basis))
				.map((column) => (
					<td key={column.heading} className={`px-3 py-2 text-right whitespace-nowrap tabular-nums ${isJudgedColumn(column, basis) ? "text-primary font-medium" : ""}`}>
						{column.cell(session)}
					</td>
				))}
		</tr>
	);
}

function SessionTable({ label, basis, sessions, showRule, onOpenActivity }: { label: string; basis: RunComparisonBasis; sessions: readonly RunComparisonSessionDto[]; showRule: boolean; onOpenActivity: (activityId: number) => void }) {
	const zebra = sessions.length > ZEBRA_ABOVE_ROWS;
	return (
		<div className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
			<table aria-label={`${label} sessions`} className="w-full text-sm">
				<thead>
					<tr>
						<th scope="col" className="bg-surface text-secondary sticky left-0 px-3 py-2 text-left font-medium whitespace-nowrap">
							Date
						</th>
						{columns
							.filter((column) => shownByBasis(column.paceOnly === true, basis))
							.map((column) => (
								<th
									key={column.heading}
									scope="col"
									title={basis === "peak" && column.peakContext ? "Context only: the session average is padded by easy running" : undefined}
									className={`bg-surface px-3 py-2 text-right whitespace-nowrap ${isJudgedColumn(column, basis) ? "" : "font-medium"} ${headerClass(column, basis)}`}
								>
									{column.heading}
								</th>
							))}
					</tr>
				</thead>
				<tbody>
					{[...sessions].reverse().map((session) => (
						<SessionRow key={session.activityId} session={session} zebra={zebra} basis={basis} showRule={showRule} onOpenActivity={onOpenActivity} />
					))}
				</tbody>
			</table>
		</div>
	);
}

function noSummary(group: RunWorkoutGroupDto): string {
	if (group.basis === "heartRate") {
		return "Treadmill runs compare on heart rate only; foot-pod pace never enters a verdict";
	}

	if (group.sessions.length < 6) {
		return "Fewer than 6 sessions: nothing to compare yet";
	}

	const flagged = group.sessions.filter((s) => s.z2ComplianceFlag !== null).length;
	if (group.workoutType === "longZ2" && flagged > 0) {
		return `Only ${group.sessions.length - flagged} of ${group.sessions.length} sessions are compliant planned Z2; fewer than 6 to compare yet`;
	}

	return group.basis === "peak" ? "No peak data in a comparison window" : "No pace data in a comparison window";
}

/** The one rule every session matched (`null` = none matched), or `undefined` when the group mixes rules. */
function sharedRule(sessions: readonly RunComparisonSessionDto[]): string | null | undefined {
	const rules = new Set(sessions.map((s) => s.workoutRule));
	return rules.size === 1 ? [...rules][0] : undefined;
}

/** Whether the Z4 column is empty for want of an HR zone profile: some session has FIT heart rate, none has Z4. */
function lacksZones(sessions: readonly RunComparisonSessionDto[]): boolean {
	return sessions.some((s) => s.hrSource !== "unknown") && sessions.every((s) => s.z4Min === null);
}

/** The info button of a workout type and the panel that says what it is judged on; closes on Escape, on a second click and on a pointer down outside. */
function JudgingInfo({ basis }: { basis: RunComparisonBasis }) {
	const panelId = useId();
	const [open, setOpen] = useState(false);
	const button = useRef<HTMLButtonElement>(null);
	const panel = useRef<HTMLParagraphElement>(null);

	useEffect(() => {
		if (!open) {
			return undefined;
		}

		const onPointerDown = (event: PointerEvent) => {
			const target = event.target as Node;
			if (!button.current?.contains(target) && !panel.current?.contains(target)) {
				setOpen(false);
			}
		};
		const onKeyDown = (event: KeyboardEvent) => {
			if (event.key === "Escape") {
				setOpen(false);
				button.current?.focus();
			}
		};
		document.addEventListener("pointerdown", onPointerDown);
		document.addEventListener("keydown", onKeyDown);
		return () => {
			document.removeEventListener("pointerdown", onPointerDown);
			document.removeEventListener("keydown", onKeyDown);
		};
	}, [open]);

	return (
		<>
			<button
				ref={button}
				type="button"
				aria-label="How this type is judged"
				aria-expanded={open}
				aria-controls={panelId}
				onClick={() => setOpen((value) => !value)}
				className="text-muted hover:text-primary focus-visible:outline-brand flex h-11 w-11 cursor-pointer items-center justify-center rounded-full outline-none focus-visible:outline-2 sm:h-8 sm:w-8"
			>
				<Info aria-hidden="true" className="h-4 w-4" />
			</button>
			<p ref={panel} id={panelId} hidden={!open} className="border-hairline bg-surface text-secondary absolute top-full left-0 z-30 mt-2 w-full max-w-sm rounded-lg border p-3 text-xs shadow-lg">
				{basisLines[basis]}
			</p>
		</>
	);
}

/** One comparison group — a workout type or one route of a long run: its verdict as the API judged it, the first-to-latest change (the API's summary sentence only when the API sent none), the matched rule in the header (or under each date in a mixed group) and the session table with a Settings hint when the Z4 minutes are all missing. */
export function RunGroupView({ group, index = 0, onOpenActivity }: { group: RunWorkoutGroupDto; index?: number; onOpenActivity: (activityId: number) => void }) {
	const headingId = useId();
	const label = group.route === null ? workoutLabels[group.workoutType] : `${workoutLabels[group.workoutType]} — ${group.route}`;
	const { label: verdictLabel, tone, Icon } = verdicts[group.verdict];
	const shared = sharedRule(group.sessions);
	const flagged = group.sessions.filter((s) => s.z2ComplianceFlag !== null).length;
	return (
		<section id={sectionId(group.workoutType, group.route, index)} aria-labelledby={headingId} className="flex scroll-mt-28 flex-col gap-3">
			<h2 id={headingId} className="text-lg font-semibold">
				{label}{" "}
				<span className="text-muted text-sm font-normal">
					{plural(group.sessions.length, "session", "sessions")}
					{shared !== undefined && (shared === null ? ` · ${noRule.toLowerCase()}` : ` · rule ${shared}`)}
				</span>
			</h2>
			<div className="relative flex flex-wrap items-center gap-x-2 text-sm">
				<span className={`inline-flex items-center gap-1 font-medium ${tone}`}>
					<Icon aria-hidden="true" className="h-4 w-4" />
					{verdictLabel}
				</span>
				<JudgingInfo basis={group.basis} />
				{group.verdictSummary === null && <span className="text-secondary">{noSummary(group)}</span>}
			</div>
			{group.deltas !== null && <Changes deltas={group.deltas} basis={group.basis} sessionCount={group.sessions.length - flagged} />}
			{flagged > 0 && (
				<p className="text-caution text-xs">
					{plural(flagged, "planned-Z2 run", "planned-Z2 runs")} over the Z2 ceilings {flagged === 1 ? "is" : "are"} flagged below and left out of the deltas and verdict.
				</p>
			)}
			<SessionTable label={label} basis={group.basis} sessions={group.sessions} showRule={shared === undefined} onOpenActivity={onOpenActivity} />
			{lacksZones(group.sessions) && (
				<p className="text-muted text-xs">
					No Z4 minutes: zone time needs an HR zone profile for these dates. Add one in{" "}
					<Link to="/settings" className={inlineLink}>
						Settings
					</Link>
					, then reprocess the activities.
				</p>
			)}
		</section>
	);
}
