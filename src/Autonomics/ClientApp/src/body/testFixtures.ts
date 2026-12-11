import type { BodyMeasurementDto } from "../api/types";

/** A reading with no value in any column. */
export function emptyReading(kind: BodyMeasurementDto["kind"], measuredLocal: string, seq = 0): BodyMeasurementDto {
	return {
		kind,
		measuredLocal,
		seq,
		date: measuredLocal.slice(0, 10),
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
		weightTrendKg: null,
	};
}

/** Invented numbers: two scale readings on one day, one on the next, and one tape reading. */
export const readings: BodyMeasurementDto[] = [
	{ ...emptyReading("scale", "2026-11-10 07:05:00"), weightKg: 80.4, weightTrendKg: 80.31, bodyFatPercent: 18.2, fatFreeKg: 65.7, muscleMassKg: 36.1 },
	{ ...emptyReading("scale", "2026-11-10 19:40:00", 1), weightKg: 81.2, weightTrendKg: 80.55, bodyFatPercent: 18.6, fatFreeKg: 66.1, muscleMassKg: 36.3 },
	{ ...emptyReading("scale", "2026-11-11 07:10:00"), weightKg: 80.8, weightTrendKg: 80.62, bodyFatPercent: 18.9, fatFreeKg: 65.5 },
	{ ...emptyReading("tape", "2026-11-11 08:00:00"), waistCm: 84.5, hipCm: 99.2, waistHipRatio: 0.85 },
];
