import { AlertTriangle, ChevronRight } from "lucide-react";
import { useId } from "react";
import type { StrengthAdviceDto, StrengthAdviceVerdict, StrengthCellDto, StrengthExerciseDto, StrengthRoutineDto, StrengthSessionDto } from "../api/types";
import { dateButton } from "../components/linkStyles";
import { Value } from "../components/Value";
import { ZEBRA_ABOVE_ROWS } from "../components/zebra";
import { formatDecimal, formatGrouped, formatKg, formatSignedKg, formatWhole, plural } from "../format/number";
import { formatDurationHm, formatMonthDay, formatShortDay } from "../format/time";
import { routineAnchor } from "./routineAnchor";

const noData = "No data";
const outlierTitle = "Flagged outlier (excluded from delta)";

const th = "bg-surface px-3 py-2 font-medium whitespace-nowrap text-secondary";
/** Narrow screens cap the Exercise column and wrap long names so Δ kg and the sessions stay visible; from sm up it is one line. */
const exerciseWidth = "w-40 max-w-40 min-w-40 break-words whitespace-normal sm:w-auto sm:max-w-none sm:min-w-0 sm:whitespace-nowrap";

/** A number or a dash saying there is no data. */
const num = (value: number | null, format: (v: number) => string) => <Value value={value} format={format} missing={noData} />;

function Duration({ session }: { session: StrengthSessionDto }) {
	const moving = session.movingS !== null && session.movingS > 0 ? session.movingS : null;
	const seconds = moving ?? session.durationS;
	if (seconds === null) {
		return <Value value={null} format={formatDurationHm} missing={noData} />;
	}

	const timer = moving !== null && session.durationS !== null && session.durationS !== moving ? `Timer ${formatDurationHm(session.durationS)}` : undefined;
	return <span title={timer}>{formatDurationHm(seconds)}</span>;
}

function SessionTable({ routine, onOpenActivity }: { routine: StrengthRoutineDto; onOpenActivity: (activityId: number) => void }) {
	const zebra = routine.sessions.length > ZEBRA_ABOVE_ROWS;
	const headings = ["Duration", "Sets", "Reps", "Tonnage (kg)", "Avg HR", "Max HR", "Anaer TE", "Load"];
	return (
		<div className="border-hairline bg-surface relative w-full overflow-x-auto rounded-lg border">
			<table aria-label={`${routine.routine} sessions`} className="w-full text-sm">
				<thead>
					<tr>
						<th scope="col" className={`${th} text-left`}>
							Date
						</th>
						{headings.map((heading) => (
							<th key={heading} scope="col" className={`${th} text-right`}>
								{heading}
							</th>
						))}
					</tr>
				</thead>
				<tbody>
					{[...routine.sessions].reverse().map((session) => (
						<tr key={session.activityId} className={`border-hairline border-t ${zebra ? "even:bg-surface-muted" : ""}`}>
							<td className="px-3 py-2 text-left whitespace-nowrap">
								<button type="button" aria-label={`Details for ${formatShortDay(session.date)}`} onClick={() => onOpenActivity(session.activityId)} className={dateButton}>
									{formatShortDay(session.date)}
								</button>
							</td>
							{[
								<Duration key="duration" session={session} />,
								num(session.sets, formatWhole),
								num(session.reps, formatWhole),
								num(session.tonnageKg, formatGrouped),
								num(session.avgHrBpm, formatWhole),
								num(session.maxHrBpm, formatWhole),
								num(session.anaerobicTe, formatDecimal),
								num(session.trainingLoad, formatDecimal),
							].map((content, index) => (
								<td key={headings[index]} className="px-3 py-2 text-right whitespace-nowrap tabular-nums">
									{content}
								</td>
							))}
						</tr>
					))}
				</tbody>
			</table>
		</div>
	);
}

/** Column headers by session: `MM-DD`, with `#1`, `#2` when several sessions share a day. */
function columnLabels(sessions: readonly StrengthSessionDto[]): Map<number, string> {
	return new Map(
		sessions.map((session) => {
			const sameDay = sessions.filter((other) => other.date === session.date);
			const label = formatMonthDay(session.date);
			return [session.activityId, sameDay.length > 1 ? `${label} #${sameDay.indexOf(session) + 1}` : label];
		}),
	);
}

/** The reps per set, averaged over the cell's sets; `null` without both counts, with no set or with no rep. */
function repsPerSet(cell: StrengthCellDto): number | null {
	return cell.sets === null || cell.reps === null || cell.sets === 0 || cell.reps === 0 ? null : Math.round(cell.reps / cell.sets);
}

/** `3 sets · 15 reps · Volume 750.0 kg`, leaving out the parts that are missing. */
function cellTitle(cell: StrengthCellDto): string | undefined {
	const parts = [cell.sets === null ? null : plural(cell.sets, "set", "sets"), cell.reps === null ? null : plural(cell.reps, "rep", "reps"), cell.volumeKg === null ? null : `Volume ${formatKg(cell.volumeKg)}`];
	const present = parts.filter((part) => part !== null);
	return present.length === 0 ? undefined : present.join(" · ");
}

function MatrixCell({ cell }: { cell: StrengthCellDto | undefined }) {
	if (cell === undefined || !cell.performed) {
		return (
			<td className="text-faint px-3 py-2 text-right whitespace-nowrap">
				<span title="Not performed">—</span>
			</td>
		);
	}

	const reps = repsPerSet(cell);
	const times = reps === null ? "" : ` ×${reps}`;
	if (cell.maxWeightKg === null) {
		return (
			<td title={cellTitle(cell)} className="px-3 py-2 text-right whitespace-nowrap tabular-nums">
				<span className="text-muted" title="Bodyweight">
					{`BW${times}`}
				</span>
			</td>
		);
	}

	return (
		<td title={cellTitle(cell)} className="px-3 py-2 text-right whitespace-nowrap tabular-nums">
			{cell.outlier ? (
				<span className="text-caution inline-flex items-center justify-end gap-1" title={outlierTitle}>
					<AlertTriangle aria-hidden="true" className="h-3.5 w-3.5" />
					<span className="sr-only">Flagged outlier</span>
					{`${formatDecimal(cell.maxWeightKg)}${times}`}
				</span>
			) : (
				`${formatDecimal(cell.maxWeightKg)}${times}`
			)}
		</td>
	);
}

/** The colour of a change, from the value as shown: a change that rounds to zero is neutral. */
function deltaTone(value: number): string {
	const shown = Number(formatDecimal(value));
	return shown > 0 ? "text-good" : shown < 0 ? "text-bad" : "text-muted";
}

const adviceLabels: Record<StrengthAdviceVerdict, string> = { addLoad: "Add load", hold: "Hold", tooLight: "Too light" };
const adviceTones: Record<StrengthAdviceVerdict, string> = { addLoad: "text-good", hold: "text-muted", tooLight: "text-caution" };

/** What the advisor read and suggests: the working sets of the session it read, the warm-ups it left out, the weight it suggests and, on a verdict that changes the load, whose the RIR check is. */
function adviceNote(advice: StrengthAdviceDto): string {
	const sets = advice.workingSets.map((set) => (set.weightKg === null ? `${set.reps} reps BW` : `${set.reps} × ${formatKg(set.weightKg)}`)).join(", ");
	const parts = [`Read ${plural(advice.workingSets.length, "working set", "working sets")}: ${sets} on ${formatMonthDay(advice.sessionDate)}`];
	if (advice.warmupSetsIgnored > 0) {
		parts.push(`${plural(advice.warmupSetsIgnored, "warm-up set", "warm-up sets")} ignored`);
	}

	if (advice.suggestedWeightKg !== null) {
		parts.push(`Suggested ${formatKg(advice.suggestedWeightKg)}`);
	} else if (advice.verdict !== "hold" && advice.workingSets.every((set) => set.weightKg === null)) {
		parts.push("add reps or a harder variation");
	}

	if (advice.verdict !== "hold") {
		parts.push("the ≤1 RIR check is yours");
	}

	return parts.join(" · ");
}

function AdviceCell({ advice }: { advice: StrengthAdviceDto | null }) {
	if (advice === null) {
		return (
			<td className="text-faint px-3 py-2 text-left whitespace-nowrap">
				<span>—</span>
			</td>
		);
	}

	return (
		<td className="px-3 py-2 text-left">
			<span className={`font-medium ${adviceTones[advice.verdict]}`}>{adviceLabels[advice.verdict]}</span>
			<p className="text-muted text-xs">{adviceNote(advice)}</p>
		</td>
	);
}

function DeltaCell({ exercise }: { exercise: StrengthExerciseDto }) {
	const { deltaKg, firstThirdKg, lastThirdKg } = exercise;
	return (
		<td className="px-3 py-2 text-right whitespace-nowrap tabular-nums">
			{deltaKg === null || firstThirdKg === null || lastThirdKg === null ? (
				<Value value={null} format={formatSignedKg} missing="Fewer than 2 non-outlier weighted sessions" />
			) : (
				<span className={`font-medium ${deltaTone(deltaKg)}`} title={`${formatKg(firstThirdKg)} → ${formatKg(lastThirdKg)}`}>
					{formatSignedKg(deltaKg)}
				</span>
			)}
		</td>
	);
}

function ExerciseMatrix({ routine, onOpenActivity }: { routine: StrengthRoutineDto; onOpenActivity: (activityId: number) => void }) {
	const hintId = useId();
	if (routine.exercises.length === 0) {
		return <p className="border-hairline bg-surface text-muted rounded-lg border p-4 text-sm">No tracked strength exercises in this routine</p>;
	}

	const labels = columnLabels(routine.sessions);
	const newestFirst = [...routine.sessions].reverse();
	return (
		<div className="flex flex-col gap-2">
			<div className="border-hairline bg-surface relative w-full overflow-x-auto rounded-lg border">
				<span id={hintId} className="sr-only">
					open details
				</span>
				<table aria-label={`${routine.routine} exercises`} className="w-full text-sm">
					<thead>
						<tr>
							<th scope="col" className={`bg-surface text-secondary px-3 py-2 font-medium ${exerciseWidth} sticky left-0 z-10 text-left`}>
								Exercise
							</th>
							<th scope="col" className={`${th} text-right`}>
								Δ kg
							</th>
							<th scope="col" className={`${th} text-left`}>
								Advice
							</th>
							{newestFirst.map((session) => (
								<th key={session.activityId} scope="col" className={`${th} text-right tabular-nums`}>
									<button type="button" aria-describedby={hintId} onClick={() => onOpenActivity(session.activityId)} className={dateButton}>
										{labels.get(session.activityId)}
									</button>
								</th>
							))}
						</tr>
					</thead>
					<tbody>
						{routine.exercises.map((exercise) => (
							<tr key={exercise.exercise} className="border-hairline border-t">
								<th scope="row" className={`bg-surface sticky left-0 px-3 py-2 text-left font-normal ${exerciseWidth}`}>
									{exercise.exercise}
								</th>
								<DeltaCell exercise={exercise} />
								<AdviceCell advice={exercise.advice} />
								{newestFirst.map((session) => (
									<MatrixCell key={session.activityId} cell={exercise.cells.find((cell) => cell.activityId === session.activityId)} />
								))}
							</tr>
						))}
					</tbody>
				</table>
			</div>
			<p className="text-muted text-xs">kg × reps per set (average over the sets)</p>
		</div>
	);
}

const focus = "outline-none focus-visible:outline-2 focus-visible:outline-brand";

/** One routine: the exercise matrix first (weight × reps per set, with the API's outlier flags and thirds deltas), its sessions behind a disclosure. */
export function StrengthRoutineView({ routine, index, onOpenActivity }: { routine: StrengthRoutineDto; index: number; onOpenActivity: (activityId: number) => void }) {
	const headingId = useId();
	return (
		<section id={routineAnchor(index)} aria-labelledby={headingId} className="flex scroll-mt-20 flex-col gap-3">
			<h2 id={headingId} className="text-lg font-semibold">
				{routine.routine} <span className="text-muted text-sm font-normal">{plural(routine.sessions.length, "session", "sessions")}</span>
			</h2>
			<ExerciseMatrix routine={routine} onOpenActivity={onOpenActivity} />
			<details className="group">
				<summary className={`text-secondary hover:text-primary flex min-h-11 cursor-pointer list-none items-center gap-1 text-sm font-medium [&::-webkit-details-marker]:hidden ${focus}`}>
					<ChevronRight aria-hidden="true" className="h-4 w-4 transition-transform group-open:rotate-90" />
					Sessions ({routine.sessions.length})
				</summary>
				<div className="mt-2">
					<SessionTable routine={routine} onOpenActivity={onOpenActivity} />
				</div>
			</details>
		</section>
	);
}
