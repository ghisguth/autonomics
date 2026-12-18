import type {
	DigestObservationDto,
	SummaryResponse,
	WeeklyAdherenceDto,
	WeeklyBodyDto,
	WeeklyResponse,
	WeeklyReviewDto,
	WeeklyReviewMetric,
	WeeklyReviewMetricDto,
	WeeklyRollupDto,
	WeeklyTrainingDto,
	WeeklyWellnessDto,
} from "../../src/api/types";
import { addDays } from "../../src/dateRange/range";
import { bodyReadings, noWeeklyBody } from "./body";
import { mondayOf, rangeDays, weekdayOf } from "./calendar";
import { round } from "./random";
import { runSessions } from "./runs";
import { mean, sum } from "./stats";
import { strengthSessions } from "./strength";
import { defaultRange } from "./throttle";
import { isEmpty } from "../../src/summary/weeklyCharts";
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
		// The block starts 27 days before the range's last day, so that day is week 4: a deload week 10 days out from its re-test.
		trainingCalendar: { blockName: "Spring base", weekNumber: 4, weekType: "deload", retestDate: addDays(defaultRange.to, 10), daysUntilRetest: 10 },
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
	trainingCalendar: null,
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
	const training = empty ? noTraining : trainingOf(from, to);

	// Invented adherence of an active week: one quality and one compliant long run whenever the week ran, strength judged by the 2 minimum.
	const quality = training.runSessions > 0 ? 1 : 0;
	const adherence: WeeklyAdherenceDto | null = empty
		? null
		: {
				qualityRuns: quality,
				plannedQualityRuns: 1,
				longRuns: quality,
				compliantLongRuns: quality,
				plannedLongRuns: 1,
				strengthSessions: training.strengthSessions,
				plannedStrengthMin: 2,
				plannedStrengthSessions: 3,
				slotsMet: (quality >= 1 ? 1 : 0) + (quality >= 1 ? 1 : 0) + (training.strengthSessions >= 2 ? 1 : 0),
				slotsTotal: 3,
			};
	return {
		weekStart,
		from,
		to,
		days: rangeDays.filter((date) => date >= from && date <= to).length,
		daysWithData: days.length,
		adherence,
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
		training,
		body: empty ? noWeeklyBody : body,
	};
}

/** Template-shaped sentences, illustrative, not computed from the fixture weeks; load is absent (suppressed when hrv fires). */
const fixtureDigest: DigestObservationDto[] = [
	{ topic: "hrv", value: 60, baseline: 50, text: "HRV averaged 60.0 ms, 20% above the previous 4 weeks (50.0 ms), while total load was 100% higher (200.0 vs 100.0)" },
	{ topic: "restingHr", value: 52, baseline: 50, text: "Resting HR averaged 52.0 bpm, 2.0 bpm above the previous 4 weeks (50.0 bpm)" },
	{ topic: "longRun", value: 1.047, baseline: 0.954, text: "Long Z2 run at 7:35/km and 126 bpm, against 7:53/km and 133 bpm over the 2 long runs of the previous 4 weeks: 10% more distance per heartbeat" },
	{ topic: "weight", value: 80.1, baseline: 79.05, text: "Weight averaged 80.10 kg over the last 4 weeks, 1.05 kg above the 4 weeks before (79.05 kg), 0.26 kg/week; fat-free mass +0.42 kg" },
];

/** The server's rounding, away from zero: 1 decimal, sleep seconds whole. */
function away(value: number, digits: number): number {
	const factor = 10 ** digits;
	return (Math.sign(value) * Math.round(Math.abs(value) * factor)) / factor;
}

/** The API's review of the fixture weeks: W the last full non-empty week, the baseline the up to 4 full weeks before it, nightly sleep over the nights that have sleep — the numbers the strip shows. */
function reviewOf(weeks: WeeklyRollupDto[]): WeeklyReviewDto | null {
	const full = weeks.filter((week) => week.days === 7 && !isEmpty(week));
	if (full.length < 2) {
		return null;
	}

	const latest = full[full.length - 1];
	const prior = full[full.length - 2];
	const baseline = full.slice(-5, -1);
	const nightlySleep = (week: WeeklyRollupDto): number | null => {
		const nights = wellnessDays.filter((day) => day.date >= week.from && day.date <= week.to && day.sleepS !== null).length;
		return week.wellness.sleepS === null || nights === 0 ? null : week.wellness.sleepS / nights;
	};
	const change = (value: number | null, other: number | null) => (value === null || other === null ? null : value - other);
	const meanOf = (values: readonly (number | null)[], digits: number) => {
		const present = values.filter((value): value is number => value !== null);
		return present.length === 0 ? null : away(present.reduce((total, value) => total + value, 0) / present.length, digits);
	};
	const metric = (name: WeeklyReviewMetric, value: number | null, difference: number | null, baselineMean: number | null, digits: number): WeeklyReviewMetricDto => ({
		metric: name,
		value: value === null ? null : away(value, digits),
		change: difference === null ? null : away(difference, digits),
		mean: baselineMean,
	});
	return {
		weekStart: latest.weekStart,
		baselineWeeks: baseline.length,
		metrics: [
			metric(
				"totalLoad",
				latest.training.totalLoad,
				change(latest.training.totalLoad, prior.training.totalLoad),
				meanOf(
					baseline.map((week) => week.training.totalLoad),
					1,
				),
				1,
			),
			metric(
				"runDistanceKm",
				latest.training.runDistanceKm,
				change(latest.training.runDistanceKm, prior.training.runDistanceKm),
				meanOf(
					baseline.map((week) => week.training.runDistanceKm),
					1,
				),
				1,
			),
			metric(
				"strengthSessions",
				latest.training.strengthSessions,
				change(latest.training.strengthSessions, prior.training.strengthSessions),
				meanOf(
					baseline.map((week) => week.training.strengthSessions),
					1,
				),
				1,
			),
			metric(
				"hrvLastNightMs",
				latest.wellness.hrvLastNightMs,
				change(latest.wellness.hrvLastNightMs, prior.wellness.hrvLastNightMs),
				meanOf(
					baseline.map((week) => week.wellness.hrvLastNightMs),
					1,
				),
				1,
			),
			metric("sleepS", nightlySleep(latest), change(nightlySleep(latest), nightlySleep(prior)), meanOf(baseline.map(nightlySleep), 0), 0),
			metric(
				"weightKg",
				latest.body.weightKg,
				change(latest.body.weightKg, prior.body.weightKg),
				meanOf(
					baseline.map((week) => week.body.weightKg),
					1,
				),
				1,
			),
		],
	};
}

function buildWeekly(empty: boolean): WeeklyResponse {
	const weeks: WeeklyRollupDto[] = [];
	for (let weekStart = mondayOf(defaultRange.from); weekStart <= defaultRange.to; weekStart = addDays(weekStart, 7)) {
		weeks.push(weekOf(weekStart, empty));
	}

	return {
		from: defaultRange.from,
		to: defaultRange.to,
		weeks,
		digestWeekStart: weeks.filter((week) => week.days === 7).at(-1)?.weekStart ?? null,
		digest: empty ? [] : fixtureDigest,
		review: reviewOf(weeks),
	};
}

/** `GET /api/weekly` over the default range: Monday-to-Sunday weeks, the first and the last clipped. */
export const weekly: WeeklyResponse = buildWeekly(false);

/** `GET /api/weekly` in the `empty` scenario: the same weeks with nothing in them. */
export const weeklyEmpty: WeeklyResponse = buildWeekly(true);
