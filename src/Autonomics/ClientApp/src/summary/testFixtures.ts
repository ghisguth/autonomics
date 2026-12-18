import type { SummaryResponse, WeeklyAdherenceDto, WeeklyBodyDto, WeeklyRollupDto, WeeklyTrainingDto, WeeklyWellnessDto } from "../api/types";

/** Invented numbers shared by the summary tests; never local data. */
export const summary: SummaryResponse = {
	from: "2026-08-14",
	to: "2026-11-18",
	days: 97,
	daysWithData: 90,
	vo2Max: { first: 50, firstDate: "2026-08-15", latest: 51.5, latestDate: "2026-11-10", change: 1.5 },
	hrvLastNightMsAvg: 48.5,
	restingHrBpmAvg: 52.3,
	sleepScoreAvg: 81.6,
	readinessScoreAvg: 64.2,
	stressAvg: 27.4,
	runSessions: 31,
	runDistanceKm: 245.7,
	runTimeS: 154_800,
	strengthSessions: 18,
	swimSessions: 4,
	totalLoad: 9120.5,
	trainingCalendar: null,
};

/** Nothing recorded: every average is null, every count is a real zero. */
export const emptySummary: SummaryResponse = {
	...summary,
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

const noBody: WeeklyBodyDto = {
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

export function week(
	weekStart: string,
	overrides: { from?: string; to?: string; days?: number; daysWithData?: number; wellness?: Partial<WeeklyWellnessDto>; training?: Partial<WeeklyTrainingDto>; adherence?: WeeklyAdherenceDto | null; body?: Partial<WeeklyBodyDto> } = {},
): WeeklyRollupDto {
	return {
		weekStart,
		from: overrides.from ?? weekStart,
		to: overrides.to ?? weekStart,
		days: overrides.days ?? 7,
		daysWithData: overrides.daysWithData ?? 7,
		wellness: { ...noWellness, ...overrides.wellness },
		training: { ...noTraining, ...overrides.training },
		adherence: overrides.adherence ?? null,
		body: { ...noBody, ...overrides.body },
	};
}

/** First week clipped to three days, a full week, and a rest week with no data at all. */
export const weeks: WeeklyRollupDto[] = [
	week("2026-08-10", {
		from: "2026-08-14",
		to: "2026-08-16",
		days: 3,
		daysWithData: 3,
		wellness: { hrvLastNightMs: 47.2, restingHrBpm: 53, sleepScore: 80.5, readinessScore: 63, stressAvg: 28, sleepS: 154_800, vo2Max: 50 },
		training: { runSessions: 2, runDistanceKm: 14.3, runTimeS: 5000, strengthSessions: 1, swimSessions: 0, swimDistanceM: 0, totalLoad: 310.5 },
		body: { weightKg: 80.6 },
	}),
	week("2026-08-17", {
		to: "2026-08-23",
		wellness: { hrvLastNightMs: 49.9, restingHrBpm: 52, sleepScore: 82, readinessScore: 65, stressAvg: 26, sleepS: 90_000, vo2Max: 50.4 },
		training: { runSessions: 3, runDistanceKm: 30, runTimeS: 10_000, strengthSessions: 2, swimSessions: 1, swimDistanceM: 800, totalLoad: 600 },
		body: { weightKg: 80.2 },
	}),
	week("2026-08-24", { to: "2026-08-30", daysWithData: 0 }),
];
