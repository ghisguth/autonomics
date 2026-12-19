import { Trophy } from "lucide-react";
import { Link } from "react-router";
import type { ReactNode } from "react";
import type { ActivityDetailDto, WorkoutType } from "../api/types";
import { WORKOUT_TYPES } from "../api/types";
import { actionLink, inlineLink } from "../components/linkStyles";
import { Value } from "../components/Value";
import { formatDecimal, formatGrouped, formatKm, formatWhole } from "../format/number";
import { hrSourceLabel } from "../format/labels";
import { formatClock, formatPace } from "../format/time";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import { workoutLabels } from "../runs/verdicts";

const notRecorded = "Not recorded";
const th = "px-3 py-2 text-right font-medium text-secondary";
const td = "px-3 py-2 text-right tabular-nums";
const control = "border-hairline-strong bg-surface text-primary h-11 sm:h-9 rounded-md border px-2 text-sm outline-none focus-visible:outline-2 focus-visible:outline-brand";

/** One stat row: the label, then the value (`Value` for the nulls); the two columns of the stat list. */
function Row({ label, value }: { label: string; value: ReactNode }) {
	return (
		<>
			<dt className="text-muted">{label}</dt>
			<dd className="text-right tabular-nums">{value}</dd>
		</>
	);
}

/** The workout type as the API stored it: its label when the key is known, the raw string otherwise. */
function workoutTypeLabel(workoutType: string): string {
	const known = WORKOUT_TYPES.find((candidate) => candidate === workoutType);
	return known === undefined ? workoutType : workoutLabels[known];
}

/** The workout type cell: text for every kind, and for a run with a known type the override select plus, when the stored type is a manual override, the reset button. */
function WorkoutTypeCell({ detail, onWorkoutTypeChange, saving, offline = false }: { detail: ActivityDetailDto; onWorkoutTypeChange?: (workoutType: WorkoutType | null) => void; saving?: boolean; offline?: boolean }) {
	const workoutType = detail.activity.workoutType ?? "";
	const known = WORKOUT_TYPES.find((candidate) => candidate === workoutType);
	if (detail.activity.kind !== "run" || known === undefined) {
		return <>{workoutTypeLabel(workoutType)}</>;
	}

	const disabled = saving === true || offline;
	const offlineTitle = offline ? OFFLINE_TITLE : undefined;
	return (
		<span className="inline-flex items-center justify-end gap-2">
			<select aria-label="Workout type" className={control} value={known} disabled={disabled || onWorkoutTypeChange === undefined} title={offlineTitle} onChange={(event) => onWorkoutTypeChange?.(event.target.value as WorkoutType)}>
				{WORKOUT_TYPES.map((type) => (
					<option key={type} value={type}>
						{workoutLabels[type]}
					</option>
				))}
			</select>
			{detail.workoutTypeOverridden && onWorkoutTypeChange !== undefined && (
				<button type="button" className={`${actionLink} disabled:opacity-50`} disabled={disabled} title={offlineTitle} onClick={() => onWorkoutTypeChange(null)}>
					Reset to automatic
				</button>
			)}
		</span>
	);
}

/** The stored stats of the activity: its kind's rows (a run reads Distance, Duration, Avg pace, Elevation and a swim its Distance), then the rows every kind shares (Duration first for the kinds without a run block), then the workout type and the rule. */
function StatList({ detail, onWorkoutTypeChange, saving, offline }: { detail: ActivityDetailDto; onWorkoutTypeChange?: (workoutType: WorkoutType | null) => void; saving?: boolean; offline?: boolean }) {
	const { activity } = detail;
	const durationRow = <Row label="Duration" value={<Value value={activity.durationS} format={formatClock} missing={notRecorded} />} />;
	return (
		<dl className="grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
			{(activity.kind === "run" || activity.kind === "swim") && <Row label="Distance" value={<Value value={activity.distanceM === null ? null : activity.distanceM / 1000} format={(v) => formatKm(v, 2)} missing={notRecorded} />} />}
			{activity.kind === "run" && (
				<>
					{durationRow}
					<Row label="Avg pace" value={<Value value={activity.avgPaceSPerKm} format={formatPace} missing={notRecorded} />} />
					<Row label="Elevation" value={<Value value={activity.elevationGainM} format={(v) => `${formatWhole(v)} m`} missing={notRecorded} />} />
				</>
			)}
			{activity.kind === "strength" && (
				<>
					<Row label="Sets" value={<Value value={activity.sets} format={formatWhole} missing={notRecorded} />} />
					<Row label="Reps" value={<Value value={activity.reps} format={formatWhole} missing={notRecorded} />} />
					<Row label="Tonnage" value={<Value value={activity.tonnageKg} format={(v) => `${formatGrouped(v)} kg`} missing={notRecorded} />} />
				</>
			)}
			{activity.kind !== "run" && durationRow}
			<Row label="Avg HR" value={<Value value={activity.avgHrBpm} format={(v) => `${formatWhole(v)} bpm`} missing={notRecorded} />} />
			<Row label="Max HR" value={<Value value={activity.maxHrBpm} format={(v) => `${formatWhole(v)} bpm`} missing={notRecorded} />} />
			<Row label="Aerobic TE" value={<Value value={activity.aerobicTe} format={formatDecimal} missing={notRecorded} />} />
			<Row label="Anaerobic TE" value={<Value value={activity.anaerobicTe} format={formatDecimal} missing={notRecorded} />} />
			<Row label="Load" value={<Value value={activity.trainingLoad} format={formatDecimal} missing={notRecorded} />} />
			<Row label="HR source" value={hrSourceLabel(activity.hrSource)} />
			{activity.workoutType !== null && <Row label="Workout type" value={<WorkoutTypeCell detail={detail} onWorkoutTypeChange={onWorkoutTypeChange} saving={saving} offline={offline} />} />}
			<Row label="Rule" value={detail.workoutRule ?? "No rule matched"} />
		</dl>
	);
}

/** The zone table against the profile in force, or the Settings hint when a non-strength session has no zone minutes; a strength session never has zones, so it shows neither. */
function ZoneSection({ detail }: { detail: ActivityDetailDto }) {
	if (detail.zones.length === 0) {
		if (detail.activity.kind === "strength") {
			return null;
		}

		return (
			<p className="text-muted text-xs">
				Zone minutes need an HR zone profile for these dates. Add one in{" "}
				<Link to="/settings" className={inlineLink}>
					Settings
				</Link>
				, then reprocess the activities.
			</p>
		);
	}

	return (
		<div className="flex flex-col gap-2">
			<table aria-label="Zone minutes" className="w-full text-sm">
				<thead>
					<tr>
						{["Zone", "bpm", "min", "%"].map((heading) => (
							<th key={heading} scope="col" className={th}>
								{heading}
							</th>
						))}
					</tr>
				</thead>
				<tbody>
					{detail.zones.map((zone) => (
						<tr key={zone.zone} className="border-hairline border-t">
							<td className={td}>{zone.zone}</td>
							<td className={td}>{zone.ceilingBpm === null ? `${zone.floorBpm}+` : `${zone.floorBpm}-${zone.ceilingBpm}`}</td>
							<td className={td}>{formatDecimal(zone.minutes)}</td>
							<td className={td}>
								<Value value={zone.percent} format={(v) => `${formatDecimal(v)}%`} missing={notRecorded} />
							</td>
						</tr>
					))}
				</tbody>
			</table>
			{detail.zoneProfile !== null && <p className="text-muted text-xs">Profile from {detail.zoneProfile.validFrom}</p>}
		</div>
	);
}

/** Every working set of a strength session, one table per exercise, the top set marked; the two no-data lines when the FIT file holds no sets. */
function StrengthSets({ detail }: { detail: ActivityDetailDto }) {
	if (detail.strengthExercises === null) {
		return <p className="text-muted text-sm">No per-set data: this session has no FIT file</p>;
	}

	if (detail.strengthExercises.length === 0) {
		return <p className="text-muted text-sm">The FIT file holds no working sets.</p>;
	}

	return (
		<div className="flex flex-col gap-3">
			{detail.strengthExercises.map((entry) => (
				<div key={entry.exercise} className="flex flex-col gap-1">
					<h3 className="text-sm font-medium">{entry.exercise}</h3>
					<table aria-label={`${entry.exercise} sets`} className="w-full text-sm">
						<thead>
							<tr>
								{["Set", "kg", "Reps", "Time"].map((heading) => (
									<th key={heading} scope="col" className={th}>
										{heading}
									</th>
								))}
							</tr>
						</thead>
						<tbody>
							{entry.sets.map((set) => (
								<tr key={set.setNumber} className={`border-hairline border-t ${set.topSet ? "font-semibold" : ""}`}>
									<td className={td}>
										{set.topSet && (
											<span className="text-muted inline-flex items-center gap-1 align-middle">
												<Trophy aria-hidden="true" className="h-3.5 w-3.5" />
												<span className="sr-only">Top set</span>
											</span>
										)}
										{set.setNumber}
									</td>
									<td className={td}>{set.weightKg === null ? <span className="text-muted">BW</span> : formatDecimal(set.weightKg)}</td>
									<td className={td}>
										<Value value={set.reps} format={formatWhole} missing={notRecorded} />
									</td>
									<td className={td}>
										<Value value={set.durationS} format={formatClock} missing={notRecorded} />
									</td>
								</tr>
							))}
						</tbody>
					</table>
				</div>
			))}
		</div>
	);
}

/** The drawer body: the stored stats, the matched rule, the zone table against the profile in force and, for strength, the working sets. A run's workout type is editable when `onWorkoutTypeChange` is given. */
export function ActivityDrawerView({ detail, onWorkoutTypeChange, saving, offline = false }: { detail: ActivityDetailDto; onWorkoutTypeChange?: (workoutType: WorkoutType | null) => void; saving?: boolean; offline?: boolean }) {
	return (
		<div className="flex flex-col gap-4">
			<StatList detail={detail} onWorkoutTypeChange={onWorkoutTypeChange} saving={saving} offline={offline} />
			<ZoneSection detail={detail} />
			{detail.activity.kind === "strength" && <StrengthSets detail={detail} />}
		</div>
	);
}
