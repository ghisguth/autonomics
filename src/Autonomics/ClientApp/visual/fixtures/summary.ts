import type { SummaryResponse, WeeklyBodyDto, WeeklyResponse, WeeklyRollupDto, WeeklyTrainingDto, WeeklyWellnessDto } from "../../src/api/types";
import { addDays } from "../../src/dateRange/range";
import { bodyReadings, noWeeklyBody } from "./body";
import { mondayOf, rangeDays, weekdayOf } from "./calendar";
import { round } from "./random";
import { runSessions } from "./runs";
import { mean, sum } from "./stats";
import { strengthSessions } from "./strength";
import { defaultRange } from "./throttle";
import { wellnessDays } from "./wellness";

/** A Sunday swim every other week (counted in the training blocks only: no endpoint lists swims). */
function swimsOn(date: string): boolean {
	return weekdayOf(date) === 0 && Math.floor(rangeDays.indexOf(date) / 7) % 2 === 1;
}

function trainingOf(from: string, to: string): WeeklyTrainingDto {
	const runs = runSessions.filter((entry) => entry.session.date >= from && entry.session.date <= to).map((entry) => entry.session);
	const strength = strengthSessions.filter((session) => session.date >= from && session.date <= to);
	const swims = rangeDays.filter((date) => date >= from && date <= to && swimsOn(date)).length;
	return {
		runSessions: runs.length,
		runDistanceKm: round(sum(runs.map((run) => run.distanceKm)) ?? 0, 1),
		runTimeS: round(sum(runs.map((run) => run.durationS)) ?? 0, 0),
		strengthSessions: strength.length,
		swimSessions: swims,
		swimDistanceM: swims * 1200,
		totalLoad: round((sum(runs.map((run) => run.trainingLoad)) ?? 0) + (sum(strength.map((session) => session.trainingLoad)) ?? 0), 1),
	};
}

/** `GET /api/summary` over the default range. */
export const summary: SummaryResponse = (() => {
	const vo2 = wellnessDays.filter((day) => day.vo2Max !== null);
	const first = vo2[0];
	const last = vo2[vo2.length - 1];
	const training = trainingOf(defaultRange.from, defaultRange.to);
	return {
		from: defaultRange.from,
		to: defaultRange.to,
		days: rangeDays.length,
		daysWithData: wellnessDays.length,
		vo2Max: { first: first.vo2Max, firstDate: first.date, latest: last.vo2Max, latestDate: last.date, change: round((last.vo2Max ?? 0) - (first.vo2Max ?? 0), 1) },
		hrvLastNightMsAvg: mean(wellnessDays.map((day) => day.hrvLastNightMs)),
		restingHrBpmAvg: mean(wellnessDays.map((day) => day.restingHrBpm)),
		sleepScoreAvg: mean(wellnessDays.map((day) => day.sleepScore)),
		readinessScoreAvg: mean(wellnessDays.map((day) => day.readinessScore)),
		stressAvg: mean(wellnessDays.map((day) => day.stressAvg)),
		runSessions: training.runSessions,
		runDistanceKm: training.runDistanceKm,
		runTimeS: training.runTimeS,
		strengthSessions: training.strengthSessions,
		swimSessions: training.swimSessions,
		totalLoad: training.totalLoad,
	};
})();

/** `GET /api/summary` in the `empty` scenario: no stored day, no session. */
export const summaryEmpty: SummaryResponse = {
	from: defaultRange.from,
	to: defaultRange.to,
	days: rangeDays.length,
	daysWithData: 0,
	vo2Max: { first: null, firstDate: null, latest: null, latestDate: null, change: null },
	hrvLastNightMsAvg: null,
	restingHrBpmAvg: null,
	sleepScoreAvg: null,
	readinessScoreAvg: null,
	stressAvg: null,
	runSessions: 0,
	runDistanceKm: 0,
	runTimeS: 0,
	strengthSessions: 0,
	swimSessions: 0,
	totalLoad: 0,
};

const noWellness: WeeklyWellnessDto = {
	restingHrBpm: null,
	hrvLastNightMs: null,
	stressAvg: null,
	sleepScore: null,
	readinessScore: null,
	bodyBatteryCharged: null,
	bodyBatteryDrained: null,
	loadAerobicLow: null,
	loadAerobicHigh: null,
	loadAnaerobic: null,
	steps: null,
	activeKcal: null,
	vigorousMinutes: null,
	sleepS: null,
	vo2Max: null,
};

const noTraining: WeeklyTrainingDto = { runSessions: 0, runDistanceKm: 0, runTimeS: 0, strengthSessions: 0, swimSessions: 0, swimDistanceM: 0, totalLoad: 0 };

function weekOf(weekStart: string, empty: boolean): WeeklyRollupDto {
	const from = weekStart < defaultRange.from ? defaultRange.from : weekStart;
	const end = addDays(weekStart, 6);
	const to = end > defaultRange.to ? defaultRange.to : end;
	const days = wellnessDays.filter((day) => !empty && day.date >= from && day.date <= to);
	const readings = bodyReadings.filter((reading) => !empty && reading.date >= from && reading.date <= to);
	const column = (pick: (day: (typeof days)[number]) => number | null, digits = 1) => mean(days.map(pick), digits);
	const body = Object.fromEntries(
		Object.keys(noWeeklyBody).map((key) => [
			key,
			mean(
				readings.map((reading) => reading[key as keyof WeeklyBodyDto]),
				2,
			),
		]),
	) as unknown as WeeklyBodyDto;
	const vo2 = days.map((day) => day.vo2Max).filter((value): value is number => value !== null);
	return {
		weekStart,
		from,
		to,
		days: rangeDays.filter((date) => date >= from && date <= to).length,
		daysWithData: days.length,
		wellness: empty
			? noWellness
			: {
					restingHrBpm: column((day) => day.restingHrBpm),
					hrvLastNightMs: column((day) => day.hrvLastNightMs),
					stressAvg: column((day) => day.stressAvg),
					sleepScore: column((day) => day.sleepScore),
					readinessScore: column((day) => day.readinessScore),
					bodyBatteryCharged: column((day) => day.bodyBatteryCharged),
					bodyBatteryDrained: column((day) => day.bodyBatteryDrained),
					loadAerobicLow: column((day) => day.loadAerobicLow),
					loadAerobicHigh: column((day) => day.loadAerobicHigh),
					loadAnaerobic: column((day) => day.loadAnaerobic),
					steps: round(sum(days.map((day) => day.steps)) ?? 0, 0),
					activeKcal: round(sum(days.map((day) => day.activeKcal)) ?? 0, 0),
					vigorousMinutes: round(sum(days.map((day) => day.vigorousMinutes)) ?? 0, 0),
					sleepS: round(sum(days.map((day) => day.sleepS)) ?? 0, 0),
					vo2Max: vo2.length === 0 ? null : vo2[vo2.length - 1],
				},
		training: empty ? noTraining : trainingOf(from, to),
		body: empty ? noWeeklyBody : body,
	};
}

function buildWeekly(empty: boolean): WeeklyResponse {
	const weeks: WeeklyRollupDto[] = [];
	for (let weekStart = mondayOf(defaultRange.from); weekStart <= defaultRange.to; weekStart = addDays(weekStart, 7)) {
		weeks.push(weekOf(weekStart, empty));
	}

	return { from: defaultRange.from, to: defaultRange.to, weeks, digestWeekStart: null, digest: [] };
}

/** `GET /api/weekly` over the default range: Monday-to-Sunday weeks, the first and the last clipped. */
export const weekly: WeeklyResponse = buildWeekly(false);

/** `GET /api/weekly` in the `empty` scenario: the same weeks with nothing in them. */
export const weeklyEmpty: WeeklyResponse = buildWeekly(true);
