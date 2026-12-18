import type { SettingsDto } from "../../src/api/types";

/** `GET /api/settings`: invented effective settings (not the calibration). */
export const settings: SettingsDto = {
	throttle: {
		minimumSignals: 2,
		baselineDays: 60,
		baselineGapDays: 28,
		baselineExcludedTags: ["illness"],
		minimumBaselineDays: 21,
		hrvAverageDays: 7,
		hrvSdMultiplier: 1,
		hrvStatusDays: 5,
		hrvStatusMinimumDays: 3,
		sleepAverageDays: 3,
		sleepFloorPercentile: 20,
		readinessAverageDays: 3,
		readinessFloorPercentile: 20,
		shortSleepHours: 5,
		shortSleepNights: 2,
		hrvFallingDays: 5,
		hrvFallingSdMultiplier: 0.5,
		hrvIntervalsFloorMs: null,
	},
	runClassification: {
		cadenceLockHrBpm: 162,
		cadenceLockPaceSPerKm: 390,
		z2MaxAvgHrBpm: 130,
		z2MaxZ4Min: 5,
		rules: [
			{
				name: "Long easy",
				workoutType: "longZ2",
				typeKeys: ["running"],
				minDistanceM: 15000,
				maxDistanceM: null,
				minDurationS: null,
				maxDurationS: null,
				minElevationGainMPerKm: null,
				maxElevationGainMPerKm: null,
				zone: 2,
				minZoneS: 3600,
				structuredWorkout: null,
				namePattern: null,
			},
		],
		routes: [{ name: "Midweek hills", namePattern: "(?i)\\bhills?\\b", minElevationGainM: 100, maxElevationGainM: null }],
	},
	targets: { weightMinKg: 70, weightMaxKg: 75, leanMassFloorKg: 58, plannedQualityRunsPerWeek: 1, plannedLongRunsPerWeek: 1, plannedStrengthSessionsMin: 2, plannedStrengthSessionsPerWeek: 3 },
	strength: {
		exercises: [
			{ exercise: "Goblet Squat", minReps: 8, maxReps: 12, incrementKg: 2.5 },
			{ exercise: "Pull Up", minReps: 6, maxReps: 10, incrementKg: null },
		],
	},
	trainingCalendar: {
		blocks: [{ name: "Spring base", startDate: "2026-09-01", endDate: "2026-10-26", retestDate: "2026-10-12", waveWeeks: null }],
	},
	updatedAt: "2026-10-01T09:00:00Z",
};
