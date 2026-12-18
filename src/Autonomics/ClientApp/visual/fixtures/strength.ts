import type { StrengthAdviceDto, StrengthCellDto, StrengthExerciseDto, StrengthResponse, StrengthRoutineDto, StrengthSessionDto } from "../../src/api/types";
import { rangeDays, weekdayOf } from "./calendar";
import { round, seededRandom } from "./random";
import { mean, sum } from "./stats";
import { defaultRange } from "./throttle";

interface ExercisePlan {
	name: string;
	/** The top set weight in kg of the first session, or `null` for a bodyweight exercise. */
	startKg: number | null;
	/** Kg added per session. */
	stepKg: number;
	reps: number;
}

interface RoutinePlan {
	routine: string;
	weekday: number;
	exercises: readonly ExercisePlan[];
}

/** Monday and Friday: two routines, so the matrix of each has about a dozen sessions. */
const plans: readonly RoutinePlan[] = [
	{
		routine: "Full Body A",
		weekday: 1,
		exercises: [
			{ name: "Goblet Squat", startKg: 36, stepKg: 0.5, reps: 10 },
			{ name: "Overhead Press", startKg: 26, stepKg: 0.25, reps: 8 },
			{ name: "Pull Up", startKg: null, stepKg: 0, reps: 6 },
			{ name: "Farmer Carry", startKg: 24, stepKg: 0, reps: 4 },
		],
	},
	{
		routine: "Full Body B",
		weekday: 5,
		exercises: [
			{ name: "Deadlift", startKg: 90, stepKg: 1.25, reps: 5 },
			{ name: "Bench Press", startKg: 62.5, stepKg: 0.5, reps: 6 },
			{ name: "Single Arm Incline Dumbbell Row With Pause", startKg: 52.5, stepKg: 0.5, reps: 8 },
		],
	},
];

/** Which session of a routine holds the one outlier cell (a failed lift) and which the one skipped exercise. */
const OUTLIER_SESSION = 7;
const SKIPPED_SESSION = 4;

function buildRoutine(plan: RoutinePlan, firstActivityId: number): StrengthRoutineDto {
	const random = seededRandom(20261121 + plan.weekday);
	const dates = rangeDays.filter((date) => weekdayOf(date) === plan.weekday);
	const sessions: StrengthSessionDto[] = [];
	const cells = new Map<string, StrengthCellDto[]>(plan.exercises.map((exercise) => [exercise.name, []]));
	dates.forEach((date, index) => {
		const activityId = firstActivityId + index;
		let tonnage = 0;
		let sets = 0;
		let reps = 0;
		for (const exercise of plan.exercises) {
			const skipped = index === SKIPPED_SESSION && exercise.startKg === null;
			const weight = exercise.startKg === null ? null : round(exercise.startKg + exercise.stepKg * index + (index === OUTLIER_SESSION && exercise.name === "Overhead Press" ? 4 : 0), 2);
			const volume = weight === null ? null : round(weight * exercise.reps * 3, 1);
			cells.get(exercise.name)?.push({
				activityId,
				performed: !skipped,
				sets: skipped ? null : 3,
				reps: skipped ? null : exercise.reps * 3,
				maxWeightKg: skipped ? null : weight,
				volumeKg: skipped ? null : volume,
				outlier: index === OUTLIER_SESSION && exercise.name === "Overhead Press",
			});
			tonnage += skipped ? 0 : (volume ?? 0);
			sets += skipped ? 0 : 3;
			reps += skipped ? 0 : exercise.reps * 3;
		}

		sessions.push({
			activityId,
			date,
			durationS: round(3300 + (random() - 0.5) * 600, 0),
			movingS: round(1450 + (random() - 0.5) * 200, 0),
			sets,
			reps,
			tonnageKg: round(tonnage, 1),
			avgHrBpm: round(112 + (random() - 0.5) * 8, 0),
			maxHrBpm: round(146 + (random() - 0.5) * 12, 0),
			anaerobicTe: round(1.4 + (random() - 0.5) * 0.6),
			trainingLoad: round(60 + (random() - 0.5) * 14),
		});
	});

	const last = sessions[sessions.length - 1];
	const advice = (
		verdict: StrengthAdviceDto["verdict"],
		minReps: number,
		maxReps: number,
		incrementKg: number | null,
		suggestedWeightKg: number | null,
		reps: number,
		weightKg: number | null,
		warmupSetsIgnored: number,
	): StrengthAdviceDto => ({
		verdict,
		minReps,
		maxReps,
		incrementKg,
		suggestedWeightKg,
		sessionActivityId: last.activityId,
		sessionDate: last.date,
		workingSets: [
			{ reps, weightKg },
			{ reps, weightKg },
			{ reps, weightKg },
		],
		warmupSetsIgnored,
	});
	const topOf = (name: string): number | null => {
		const row = cells.get(name) ?? [];
		return row[row.length - 1]?.maxWeightKg ?? null;
	};

	const exercises: StrengthExerciseDto[] = plan.exercises.map((exercise) => {
		const row = cells.get(exercise.name) ?? [];
		const weights = row.map((cell) => cell.maxWeightKg);
		const third = Math.max(1, Math.floor(weights.length / 3));
		const firstThirdKg = mean(weights.slice(0, third), 1);
		const lastThirdKg = mean(weights.slice(-third), 1);
		const top = topOf(exercise.name);
		const verdictAdvice =
			exercise.name === "Goblet Squat" && top !== null
				? advice("addLoad", 8, 12, 2.5, round(top + 2.5, 1), 12, top, 1)
				: exercise.name === "Pull Up"
					? advice("hold", 6, 10, null, null, 8, null, 0)
					: exercise.name === "Bench Press" && top !== null
						? advice("tooLight", 6, 10, 2.5, round(top + 5, 1), 12, top, 0)
						: null;
		return { exercise: exercise.name, cells: row, firstThirdKg, lastThirdKg, deltaKg: firstThirdKg === null || lastThirdKg === null ? null : round(lastThirdKg - firstThirdKg, 1), advice: verdictAdvice };
	});

	return { routine: plan.routine, sessions, exercises };
}

const routines: StrengthRoutineDto[] = plans.map((plan, index) => buildRoutine(plan, 7000 + index * 100));

/** Every strength session of the range, ascending: the weekly rollups and the summary count these. */
export const strengthSessions: StrengthSessionDto[] = routines.flatMap((routine) => routine.sessions).sort((a, b) => a.date.localeCompare(b.date));

/** `GET /api/strength`: the two routines with their sessions and exercise matrix. */
export const strength: StrengthResponse = {
	from: defaultRange.from,
	to: defaultRange.to,
	sessions: strengthSessions.length,
	spanDays: 90,
	sessionsPerWeek: round(strengthSessions.length / (90 / 7)),
	plannedSessionsPerWeek: 3,
	plannedSessions: round((90 / 7) * 3, 1),
	compliancePercent: round((strengthSessions.length * 100) / ((90 / 7) * 3), 1),
	totalTonnageKg: sum(strengthSessions.map((session) => session.tonnageKg)),
	setsPerWeek: round((sum(strengthSessions.map((session) => session.sets)) ?? 0) / (90 / 7)),
	workMinutesPerWeek: round((sum(strengthSessions.map((session) => session.movingS)) ?? 0) / 60 / (90 / 7)),
	routines,
};

/** `GET /api/strength` in the `empty` scenario. */
export const strengthEmpty: StrengthResponse = {
	from: defaultRange.from,
	to: defaultRange.to,
	sessions: 0,
	spanDays: 0,
	sessionsPerWeek: null,
	plannedSessionsPerWeek: 3,
	plannedSessions: round((90 / 7) * 3, 1),
	compliancePercent: 0,
	totalTonnageKg: null,
	setsPerWeek: null,
	workMinutesPerWeek: null,
	routines: [],
};
