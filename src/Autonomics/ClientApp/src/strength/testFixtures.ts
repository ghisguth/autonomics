import type { StrengthCellDto, StrengthExerciseDto, StrengthResponse, StrengthRoutineDto, StrengthSessionDto } from "../api/types";

/** An invented session; every metric is set, override what a test needs. Never local data. */
export function session(overrides: Partial<StrengthSessionDto> = {}): StrengthSessionDto {
	return {
		activityId: 5001,
		date: "2026-10-05",
		durationS: 3480,
		movingS: 1470,
		sets: 18,
		reps: 164,
		tonnageKg: 5210.5,
		avgHrBpm: 112,
		maxHrBpm: 148,
		anaerobicTe: 1.4,
		trainingLoad: 61.2,
		...overrides,
	};
}

/** An invented cell: performed with a weight, not an outlier. */
export function cell(activityId: number, overrides: Partial<StrengthCellDto> = {}): StrengthCellDto {
	return { activityId, performed: true, sets: 3, reps: 30, maxWeightKg: 40, volumeKg: 480, outlier: false, ...overrides };
}

/** An exercise whose delta is whatever a test gives it. */
export function exercise(name: string, cells: StrengthCellDto[], overrides: Partial<StrengthExerciseDto> = {}): StrengthExerciseDto {
	return { exercise: name, cells, firstThirdKg: 40, lastThirdKg: 44.7, deltaKg: 4.7, advice: null, ...overrides };
}

/** Three sessions, two of them on one day; one exercise per kind of cell and per kind of delta. */
export function routine(overrides: Partial<StrengthRoutineDto> = {}): StrengthRoutineDto {
	return {
		routine: "Full Body A",
		sessions: [session({ activityId: 5001, date: "2026-10-05" }), session({ activityId: 5002, date: "2026-10-12" }), session({ activityId: 5003, date: "2026-10-12", movingS: null, durationS: 2700 })],
		exercises: [
			exercise("Goblet Squat", [cell(5001, { maxWeightKg: 40, volumeKg: 480 }), cell(5002, { maxWeightKg: 42.5, volumeKg: 510 }), cell(5003, { maxWeightKg: 44.7, volumeKg: 536.4 })]),
			exercise("Pull Up", [cell(5001, { maxWeightKg: null, volumeKg: null }), cell(5002, { maxWeightKg: null, volumeKg: null }), cell(5003, { performed: false, maxWeightKg: null, volumeKg: null })], {
				firstThirdKg: null,
				lastThirdKg: null,
				deltaKg: null,
			}),
			exercise("Overhead Press", [cell(5001, { maxWeightKg: 30 }), cell(5002, { maxWeightKg: 31, outlier: true }), cell(5003, { maxWeightKg: 27 })], { firstThirdKg: 30, lastThirdKg: 28, deltaKg: -2 }),
			exercise("Farmer Carry", [cell(5001, { maxWeightKg: 24 }), cell(5002, { maxWeightKg: 24 }), cell(5003, { maxWeightKg: 24 })], { firstThirdKg: 24, lastThirdKg: 24, deltaKg: 0 }),
		],
		...overrides,
	};
}

/** A second routine of one session. */
export function secondRoutine(): StrengthRoutineDto {
	return {
		routine: "Full Body B",
		sessions: [session({ activityId: 6001, date: "2026-10-08" })],
		exercises: [exercise("Deadlift", [cell(6001, { maxWeightKg: 80 })], { firstThirdKg: null, lastThirdKg: null, deltaKg: null })],
	};
}

/** The two routines with their range summary. */
export const strength: StrengthResponse = {
	from: "2026-08-14",
	to: "2026-11-18",
	sessions: 4,
	spanDays: 8,
	sessionsPerWeek: 3.5,
	plannedSessionsPerWeek: 0,
	plannedSessions: 0,
	compliancePercent: null,
	totalTonnageKg: 20_842.1,
	setsPerWeek: 4.2,
	workMinutesPerWeek: 38.5,
	routines: [routine(), secondRoutine()],
};
