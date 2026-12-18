import type { DailyWellnessDto, Vo2PhaseDto, Vo2TrendDayDto, Vo2TrendDto, WellnessResponse } from "../../src/api/types";
import { dayIndexOf, rangeDays, weekdayOf } from "./calendar";
import { round, seededRandom } from "./random";
import { mean } from "./stats";
import { defaultRange } from "./throttle";

/** Days without a stored row (a watch left on the charger), so the charts show real gaps. */
const MISSING_DAYS = new Set([14, 15, 16, 44, 71]);

/** Run days (Tuesday, Thursday, Saturday): the only days Garmin refreshes VO2 max, and the days with sweat and vigorous minutes. */
export function isRunDay(date: string): boolean {
	return [2, 4, 6].includes(weekdayOf(date));
}

/** The smooth VO2 max curve: rising for 35 days, flat until day 65, then declining a little. */
function vo2Curve(index: number): number {
	if (index < 35) {
		return 49.6 + (2.2 * index) / 34;
	}

	return index < 65 ? 51.8 : 51.8 - (0.6 * (index - 64)) / 25;
}

const LOAD_FEEDBACK = ["BALANCED", "AEROBIC_LOW_FOCUS", "AEROBIC_HIGH_SHORTAGE", "BALANCED", "ANAEROBIC_SHORTAGE", "ABOVE_TARGETS"];
const TRAINING_STATUSES = [5, 4, 6];

function clamp(value: number, low: number, high: number): number {
	return Math.min(high, Math.max(low, value));
}

function buildDays(): DailyWellnessDto[] {
	const random = seededRandom(20261119);
	const noise = (scale: number) => (random() - 0.5) * scale;
	const days: DailyWellnessDto[] = [];
	rangeDays.forEach((date, i) => {
		const run = isRunDay(date);
		const bloodPressureDay = [1, 4].includes(weekdayOf(date));
		const hrv = clamp(55 + 8 * Math.sin(i / 6) + noise(6), 40, 70);
		const acwr = 1.05 + 0.25 * Math.sin(i / 10);
		const acuteLoad = 340 + 60 * Math.sin(i / 10) + noise(30);
		const row: DailyWellnessDto = {
			date,
			bpSystolic: bloodPressureDay ? round(118 + 4 * Math.sin(i / 9) + noise(6), 0) : null,
			bpDiastolic: bloodPressureDay ? round(76 + 3 * Math.sin(i / 9) + noise(5), 0) : null,
			restingHrBpm: round(48 + 3 * Math.sin(i / 9) + noise(2), 0),
			maxHrBpm: round(run ? 168 + noise(24) : 112 + noise(30), 0),
			spo2AvgPercent: round(96 + noise(1.5)),
			spo2LowestPercent: round(90 + noise(4)),
			spo2SleepAvgPercent: round(95 + noise(1.5)),
			respirationWakingAvg: round(14 + noise(1.5)),
			respirationSleepAvg: round(13 + noise(1.2)),
			readinessScore: round(62 + 10 * Math.sin(i / 6 + 2) + noise(8), 0),
			recoveryTimeH: round(run ? 14 + noise(8) : 4 + noise(6), 0),
			hrvLastNightMs: round(hrv),
			hrv7dAvgMs: round(55 + 5 * Math.sin((i - 3) / 6)),
			hrvStatus: hrv >= 48 ? "BALANCED" : hrv >= 44 ? "UNBALANCED" : "LOW",
			hrvBaselineLowUpperMs: 44,
			hrvBaselineBalancedLowMs: 48,
			hrvBaselineBalancedUpperMs: 62,
			sleepScore: round(78 + 7 * Math.sin(i / 7 + 1) + noise(6), 0),
			sleepS: round(7 * 3600 + 2200 * Math.sin(i / 7) + noise(3600), 0),
			sleepDeepPercent: round(18 + noise(4)),
			sleepRemPercent: round(21 + noise(4)),
			sleepStressAvg: round(16 + noise(5)),
			stressAvg: round(30 + 8 * Math.sin(i / 8) + noise(8)),
			bodyBatteryCharged: round(70 + noise(20), 0),
			bodyBatteryDrained: round(65 + noise(25), 0),
			vo2Max: run ? round(vo2Curve(i) + noise(0.3)) : null,
			fitnessAge: run ? 29 : null,
			heatAcclimationPercent: round(20 + 10 * Math.sin(i / 15) + noise(3)),
			altitudeAcclimationPercent: round(4 + noise(3)),
			loadAerobicLow: round(190 + noise(70)),
			loadAerobicHigh: round(130 + noise(60)),
			loadAnaerobic: round(30 + noise(25)),
			loadAerobicLowTargetMin: 140,
			loadAerobicLowTargetMax: 280,
			loadAerobicHighTargetMin: 100,
			loadAerobicHighTargetMax: 220,
			loadAnaerobicTargetMin: 20,
			loadAnaerobicTargetMax: 80,
			loadBalanceFeedback: LOAD_FEEDBACK[Math.floor(i / 7) % LOAD_FEEDBACK.length],
			acwr: round(acwr, 2),
			acuteLoad: round(acuteLoad),
			chronicLoad: round(acuteLoad / acwr),
			acuteLoadOptimalMin: 250,
			acuteLoadOptimalMax: 450,
			acwrStatus: acwr < 1.25 ? "OPTIMAL" : "HIGH",
			trainingStatus: TRAINING_STATUSES[Math.floor(i / 12) % TRAINING_STATUSES.length],
			fitnessTrend: i < 35 ? 3 : 2,
			steps: round(9000 + 3500 * Math.sin(i / 4) + noise(3000), 0),
			// Weekends carry the higher Garmin goal, so the compliance strip mixes met and missed days.
			stepGoal: [0, 6].includes(weekdayOf(date)) ? 13000 : 10000,
			vigorousMinutes: round(run ? 32 + noise(20) : 2 + noise(4), 0),
			activeKcal: round(650 + noise(250), 0),
			bmrKcal: round(1820 + noise(20), 0),
			hydrationMl: round(2400 + noise(700), 0),
			sweatLossMl: run ? round(700 + noise(400), 0) : null,
		};
		if (!MISSING_DAYS.has(i)) {
			days.push(row);
		}
	});

	return days;
}

/** One stored wellness row per day of the default range, except a few real gaps. */
export const wellnessDays: DailyWellnessDto[] = buildDays();

const trendDays: Vo2TrendDayDto[] = wellnessDays.map((day) => {
	const index = dayIndexOf(day.date);
	return { date: day.date, vo2Max: day.vo2Max, rollingMean: round(vo2Curve(index), 2), slope: round(index < 35 ? 0.065 : index < 65 ? 0 : -0.024, 3) };
});

function phase(kind: Vo2PhaseDto["kind"], startIndex: number, endIndex: number): Vo2PhaseDto {
	const inside = wellnessDays.filter((day) => dayIndexOf(day.date) >= startIndex && dayIndexOf(day.date) <= endIndex);
	const startMean = round(vo2Curve(startIndex), 2);
	const endMean = round(vo2Curve(endIndex), 2);
	return {
		kind,
		start: rangeDays[startIndex],
		end: rangeDays[endIndex],
		days: endIndex - startIndex + 1,
		startMean,
		endMean,
		change: round(endMean - startMean, 2),
		loadAerobicHighAvg: mean(inside.map((day) => day.loadAerobicHigh)),
		loadAerobicLowAvg: mean(inside.map((day) => day.loadAerobicLow)),
		stressAvg: mean(inside.map((day) => day.stressAvg)),
		hrvLastNightMsAvg: mean(inside.map((day) => day.hrvLastNightMs)),
	};
}

const vo2Trend: Vo2TrendDto = { days: trendDays, phases: [phase("improvement", 0, 34), phase("plateau", 35, 64), phase("decline", 65, 89)] };

/** `GET /api/wellness?from=&to=&metrics=`: the rows with only the requested keys filled, and the VO2 trend when `vo2Max` is requested. */
export function wellnessResponse(metrics: readonly string[], empty: boolean): WellnessResponse {
	const keep = new Set<string>(["date", ...metrics]);
	const days = empty ? [] : wellnessDays.map((day) => Object.fromEntries(Object.entries(day).map(([key, value]) => [key, keep.has(key) ? value : null])) as unknown as DailyWellnessDto);
	return { from: defaultRange.from, to: defaultRange.to, metrics: [...metrics], days, vo2Trend: !empty && metrics.includes("vo2Max") ? vo2Trend : null };
}
