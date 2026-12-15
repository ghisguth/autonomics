import type { BodyGoalDto, BodyLastDto, BodyMeasurementDto, FitIndexKind, WeeklyBodyDto } from "../../src/api/types";
import { addDays } from "../../src/dateRange/range";
import { rangeDays, weekdayOf } from "./calendar";
import { FROZEN_TODAY } from "./clock";
import { round, seededRandom } from "./random";
import { settings } from "./settings";

/** A weekly body block with nothing measured. */
export const noWeeklyBody: WeeklyBodyDto = {
	weightKg: null,
	bmi: null,
	bodyFatPercent: null,
	fatFreeKg: null,
	subcutaneousFatPercent: null,
	visceralFat: null,
	bodyWaterPercent: null,
	skeletalMusclePercent: null,
	muscleMassKg: null,
	boneMassKg: null,
	proteinPercent: null,
	bmrKcal: null,
	metabolicAge: null,
	neckCm: null,
	shoulderCm: null,
	chestCm: null,
	waistCm: null,
	abdomenCm: null,
	hipCm: null,
	bicepsLeftCm: null,
	bicepsRightCm: null,
	thighLeftCm: null,
	thighRightCm: null,
	calfLeftCm: null,
	calfRightCm: null,
	waistHipRatio: null,
};

export function blank(kind: FitIndexKind, date: string, time: string, seq: number): BodyMeasurementDto {
	return { kind, measuredLocal: `${date}T${time}`, seq, date, ...noWeeklyBody, weightTrendKg: null };
}

/** The weigh-in gap: five weeks (35 days) without a scale reading, so the time axis shows a real hole. */
const GAP_FIRST_INDEX = 22;
const GAP_LAST_INDEX = 56;

const TREND_ALPHA = 0.3;

function buildReadings(): BodyMeasurementDto[] {
	const random = seededRandom(20261122);
	const noise = (scale: number) => (random() - 0.5) * scale;
	const readings: BodyMeasurementDto[] = [];
	let trend: number | null = null;
	rangeDays.forEach((date, i) => {
		const weekday = weekdayOf(date);
		const gap = i >= GAP_FIRST_INDEX && i <= GAP_LAST_INDEX;
		// Monday and Thursday mornings on the scale; one day has a second reading (seq 1) in the evening.
		const times = [1, 4].includes(weekday) && !gap ? ["07:10:00"] : [];
		if (i === 66) {
			times.push("21:40:00");
		}

		times.forEach((time, seq) => {
			const weight = round(74 - (1.3 * i) / 89 + noise(0.8), 2);
			trend = trend === null ? weight : round(trend + TREND_ALPHA * (weight - trend), 2);
			const bodyFat = round(17.4 - (0.7 * i) / 89 + noise(0.4));
			readings.push({
				...blank("scale", date, time, seq),
				weightKg: weight,
				bmi: round(weight / (1.78 * 1.78)),
				bodyFatPercent: bodyFat,
				fatFreeKg: round(weight * (1 - bodyFat / 100), 2),
				subcutaneousFatPercent: round(14.2 + noise(0.4)),
				visceralFat: 6,
				bodyWaterPercent: round(58.4 + noise(0.6)),
				skeletalMusclePercent: round(41.2 + noise(0.4)),
				muscleMassKg: round(56.4 + noise(0.4)),
				boneMassKg: 3.2,
				proteinPercent: round(18.6 + noise(0.3)),
				bmrKcal: round(1710 + noise(12), 0),
				metabolicAge: 31,
				weightTrendKg: trend,
			});
		});

		// A tape reading every second Sunday.
		if (weekday === 0 && Math.floor(i / 7) % 2 === 0) {
			const waist = round(83 - (1.2 * i) / 89 + noise(0.4));
			const hip = round(98 + noise(0.4));
			readings.push({
				...blank("tape", date, "08:05:00", 0),
				neckCm: round(38.4 + noise(0.2)),
				shoulderCm: round(118 + noise(0.5)),
				chestCm: round(101.5 + noise(0.5)),
				waistCm: waist,
				abdomenCm: round(85.5 + noise(0.5)),
				hipCm: hip,
				bicepsLeftCm: round(33 + noise(0.3)),
				bicepsRightCm: round(33.8 + noise(0.3)),
				thighLeftCm: round(58.2 + noise(0.4)),
				thighRightCm: round(58.9 + noise(0.4)),
				calfLeftCm: round(38 + noise(0.3)),
				calfRightCm: round(38.4 + noise(0.3)),
				waistHipRatio: round(waist / hip, 2),
			});
		}
	});

	return readings;
}

/** `GET /api/body`: every scale and tape reading of the range, ascending, with a five-week hole in the scale series. */
export const bodyReadings: BodyMeasurementDto[] = buildReadings();

const SCALE_BEFORE_DAYS = 40;
const TAPE_BEFORE_DAYS = 55;

/** `GET /api/body/last?kind=` for the span before the range (the Body page asks when a tab is empty): the one reading of each kind before it, so the notice names a last reading. */
export const bodyLastScale: BodyLastDto = { kind: "scale", date: addDays(rangeDays[0], -SCALE_BEFORE_DAYS) };
export const bodyLastTape: BodyLastDto = { kind: "tape", date: addDays(rangeDays[0], -TAPE_BEFORE_DAYS) };

/** `GET /api/body/goal?date=`: the verdict as of the range end, consistent with the generated readings above (last scale reading 2026-11-16, trend 72.98 kg inside the 70–75 kg band, fat-free 60.78 kg above the 58 kg floor); the same answer serves every scenario, as the scale tab asks it even when the range is empty. */
export const bodyGoal: BodyGoalDto = {
	date: FROZEN_TODAY,
	lastReadingDate: "2026-11-16",
	windowDays: 28,
	targets: settings.targets,
	weightTrendKg: 72.98,
	weightRateKgPerWeek: -0.1,
	bandPosition: "inBand",
	bandDistanceKg: 0,
	bandEta: null,
	fatFreeTrendKg: 60.78,
	fatFreeRateKgPerWeek: -0.05,
	floorMarginKg: 2.8,
	leanShare: null,
	leanStatus: "ok",
};
