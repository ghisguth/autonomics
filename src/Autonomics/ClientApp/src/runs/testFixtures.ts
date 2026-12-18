import type { RunComparisonDeltaDto, RunComparisonSessionDto, RunComparisonsResponse, RunWorkoutGroupDto } from "../api/types";

/** An invented session; every metric is set, override what a test needs. Never local data. */
export function session(overrides: Partial<RunComparisonSessionDto> = {}): RunComparisonSessionDto {
	return {
		activityId: 1001,
		date: "2026-10-03",
		typeKey: "running",
		workoutRule: null,
		hrSource: "strap",
		hrSourceFlagged: false,
		distanceKm: 8.04,
		durationS: 2415.4,
		avgPaceSPerKm: 300.4,
		fastest1kS: 271.6,
		fastest5kS: 1402.2,
		avgHrBpm: 152.3,
		maxHrBpm: 181,
		z4Min: 12.4,
		avgRespiration: 31.2,
		avgPowerW: 262,
		wPerBpm: 1.72,
		decouplingPercent: 3.4,
		cadenceLockExcludedMin: null,
		z2ComplianceFlag: null,
		trainingLoad: 94.5,
		...overrides,
	};
}

/** Invented deltas; every metric is set. */
export function deltas(overrides: Partial<RunComparisonDeltaDto> = {}): RunComparisonDeltaDto {
	return {
		windowSize: 2,
		firstFrom: "2026-09-05",
		firstTo: "2026-09-12",
		lastFrom: "2026-10-17",
		lastTo: "2026-10-24",
		avgPaceSPerKm: -3.2,
		fastest1kS: -6.9,
		fastest5kS: -21.4,
		avgHrBpm: 2,
		maxHrBpm: -3,
		z4Min: 1.5,
		avgRespiration: -0.5,
		avgPowerW: 4,
		wPerBpm: 0.02,
		trainingLoad: 6.2,
		...overrides,
	};
}

/** A threshold group of four sessions, judged on the peak, improving. */
export function group(overrides: Partial<RunWorkoutGroupDto> = {}): RunWorkoutGroupDto {
	return {
		workoutType: "threshold",
		route: null,
		basis: "peak",
		sessions: [session({ activityId: 1001, date: "2026-09-05" }), session({ activityId: 1002, date: "2026-09-12" }), session({ activityId: 1003, date: "2026-10-17" }), session({ activityId: 1004, date: "2026-10-24" })],
		deltas: deltas(),
		verdict: "improving",
		verdictSummary: "Fastest 1 km is 6.9 s quicker at a similar max HR.",
		...overrides,
	};
}

/** `count` sessions on consecutive days from 2026-09-01 (a September only, so count stays at most 30). */
export function sessions(count: number): RunComparisonSessionDto[] {
	return Array.from({ length: count }, (_, index) => session({ activityId: 2000 + index, date: `2026-09-${String(index + 1).padStart(2, "0")}` }));
}

/** Two groups in API order: threshold (peak), then an easy long run (steady state, one session). */
export const comparisons: RunComparisonsResponse = {
	from: "2026-08-14",
	to: "2026-11-18",
	totalRuns: 5,
	groups: [
		group(),
		group({
			workoutType: "longZ2",
			basis: "steadyState",
			sessions: [session({ activityId: 3001, date: "2026-10-10" })],
			deltas: null,
			verdict: "insufficientData",
			verdictSummary: null,
		}),
	],
};
