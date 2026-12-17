import type { ActivityDetailDto, ActivityStrengthExerciseDto, ActivityZoneDto } from "../../src/api/types";
import { hrZoneProfiles } from "./hrzones";
import { runSessions } from "./runs";
import { strength } from "./strength";

/** The first run of the range (`runSessions[0]`): the run drawer shot. */
const runEntry = runSessions[0];

/** The first session of the first routine (Full Body A, the first Monday of the range): the strength drawer shot. */
const strengthSession = strength.routines[0].sessions[0];

/** The drawer opens on these two ids (`/runs?activity=` and `/strength?activity=`). */
export const ACTIVITY_RUN_ID = runEntry.session.activityId;
export const ACTIVITY_STRENGTH_ID = strengthSession.activityId;

/** The two `activities/<id>` fixture paths; the client path is a template literal, so `fixtures.test.ts` compares these. */
export const ACTIVITY_DETAIL_PATHS = [`activities/${ACTIVITY_RUN_ID}`, `activities/${ACTIVITY_STRENGTH_ID}`];

/** The profile valid on both session dates (the newest, `hrZoneProfiles[0]`). */
const profile = hrZoneProfiles[0];
const floors = [profile.z1Floor, profile.z2Floor, profile.z3Floor, profile.z4Floor, profile.z5Floor];

/** Zones on the profile's floors with the server's ceilings (the next floor less one, the top zone open) and invented minutes. */
function zonesOf(minutes: readonly number[]): ActivityZoneDto[] {
	const total = minutes.reduce((sum, minute) => sum + minute, 0);
	return minutes.map((minute, index) => ({
		zone: index + 1,
		floorBpm: floors[index],
		ceilingBpm: index === minutes.length - 1 ? null : floors[index + 1] - 1,
		minutes: minute,
		percent: total === 0 ? null : Math.round((minute * 1000) / total) / 10,
	}));
}

/** The working sets of the first Full Body A session: every set at the cell's weight (null = bodyweight), the top set last. */
function strengthExercisesOf(activityId: number): ActivityStrengthExerciseDto[] {
	return strength.routines[0].exercises.map((row) => {
		const cell = row.cells.find((candidate) => candidate.activityId === activityId);
		const sets = cell?.sets ?? 0;
		const reps = cell === undefined || cell.sets === null || cell.reps === null || cell.sets === 0 ? null : Math.round(cell.reps / cell.sets);
		return {
			exercise: row.exercise,
			sets: Array.from({ length: sets }, (_, index) => ({
				setNumber: index + 1,
				reps,
				weightKg: cell?.maxWeightKg ?? null,
				durationS: null,
				topSet: index === sets - 1,
			})),
		};
	});
}

const runZoneMinutes = [12.1, 30.2, 12.5, runEntry.session.z4Min ?? 0, 0];

/** `GET /api/activities/{ACTIVITY_RUN_ID}`: the first run, against the profile in force, with invented zone minutes. */
export const activityRunDetail: ActivityDetailDto = {
	activity: {
		activityId: runEntry.session.activityId,
		date: runEntry.session.date,
		startTimeLocal: `${runEntry.session.date}T06:30:00`,
		kind: "run",
		typeKey: runEntry.session.typeKey,
		workoutType: runEntry.type,
		distanceM: Math.round((runEntry.session.distanceKm ?? 0) * 1000),
		durationS: runEntry.session.durationS,
		movingS: Math.round((runEntry.session.durationS ?? 0) - 120),
		avgPaceSPerKm: runEntry.session.avgPaceSPerKm,
		elevationGainM: Math.round((runEntry.session.distanceKm ?? 0) * 4),
		avgHrBpm: runEntry.session.avgHrBpm,
		maxHrBpm: runEntry.session.maxHrBpm,
		avgPowerW: runEntry.session.avgPowerW,
		avgRespiration: runEntry.session.avgRespiration,
		aerobicTe: 3.4,
		anaerobicTe: 0.3,
		trainingLoad: runEntry.session.trainingLoad,
		fastest1kS: runEntry.session.fastest1kS,
		fastest5kS: runEntry.session.fastest5kS,
		wPerBpm: runEntry.session.wPerBpm,
		decouplingPercent: runEntry.session.decouplingPercent,
		hrSource: runEntry.session.hrSource,
		z1Min: runZoneMinutes[0],
		z2Min: runZoneMinutes[1],
		z3Min: runZoneMinutes[2],
		z4Min: runZoneMinutes[3],
		z5Min: runZoneMinutes[4],
		sets: null,
		reps: null,
		tonnageKg: null,
		exercises: [],
	},
	workoutRule: runEntry.session.workoutRule,
	workoutTypeOverridden: false,
	zoneProfile: profile,
	zones: zonesOf(runZoneMinutes),
	strengthExercises: null,
};

/** `GET /api/activities/{ACTIVITY_STRENGTH_ID}`: the first Full Body A session with its working sets; no zones for a strength session. */
export const activityStrengthDetail: ActivityDetailDto = {
	activity: {
		activityId: strengthSession.activityId,
		date: strengthSession.date,
		startTimeLocal: `${strengthSession.date}T18:00:00`,
		kind: "strength",
		typeKey: "strength_training",
		workoutType: null,
		distanceM: null,
		durationS: strengthSession.durationS,
		movingS: strengthSession.movingS,
		avgPaceSPerKm: null,
		elevationGainM: null,
		avgHrBpm: strengthSession.avgHrBpm,
		maxHrBpm: strengthSession.maxHrBpm,
		avgPowerW: null,
		avgRespiration: null,
		aerobicTe: 2.4,
		anaerobicTe: strengthSession.anaerobicTe,
		trainingLoad: strengthSession.trainingLoad,
		fastest1kS: null,
		fastest5kS: null,
		wPerBpm: null,
		decouplingPercent: null,
		hrSource: "strap",
		z1Min: null,
		z2Min: null,
		z3Min: null,
		z4Min: null,
		z5Min: null,
		sets: strengthSession.sets,
		reps: strengthSession.reps,
		tonnageKg: strengthSession.tonnageKg,
		exercises: [],
	},
	workoutRule: null,
	workoutTypeOverridden: false,
	zoneProfile: null,
	zones: [],
	strengthExercises: strengthExercisesOf(strengthSession.activityId),
};
