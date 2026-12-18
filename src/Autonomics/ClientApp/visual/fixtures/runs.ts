import type { RunComparisonDeltaDto, RunComparisonSessionDto, RunComparisonsResponse, RunWorkoutGroupDto, WorkoutType } from "../../src/api/types";
import { rangeDays, weekdayOf } from "./calendar";
import { round, seededRandom } from "./random";
import { mean } from "./stats";
import { defaultRange } from "./throttle";

interface Plan {
	type: WorkoutType;
	rule: string;
	distanceKm: number;
	paceSPerKm: number;
	avgHrBpm: number;
	z4Min: number;
	basis: RunWorkoutGroupDto["basis"];
	/** The long-run route the run belongs to; absent means the unrouted group. */
	route?: string;
}

/** The run of each weekday: Tuesday threshold, Thursday intervals, Wednesday a hilly long run on its route, Saturday a long easy run. */
const planByWeekday: Readonly<Record<number, Plan>> = {
	2: { type: "threshold", rule: "Threshold", distanceKm: 8.4, paceSPerKm: 296, avgHrBpm: 158, z4Min: 14, basis: "peak" },
	3: { type: "longZ2", rule: "Long easy", route: "Midweek hills", distanceKm: 12.5, paceSPerKm: 366, avgHrBpm: 124, z4Min: 0.6, basis: "steadyState" },
	4: { type: "intervals", rule: "Intervals", distanceKm: 7.1, paceSPerKm: 318, avgHrBpm: 151, z4Min: 9, basis: "peak" },
	6: { type: "longZ2", rule: "Long easy", distanceKm: 17.5, paceSPerKm: 348, avgHrBpm: 126, z4Min: 0.4, basis: "steadyState" },
};

/** The one trail run of the range, so a group of a single session shows its "not enough data" state. */
const TRAIL_INDEX = 49;

function buildSessions(): { type: WorkoutType; basis: Plan["basis"]; route: string | null; session: RunComparisonSessionDto }[] {
	const random = seededRandom(20261120);
	const noise = (scale: number) => (random() - 0.5) * scale;
	const built: { type: WorkoutType; basis: Plan["basis"]; route: string | null; session: RunComparisonSessionDto }[] = [];
	let longRuns = 0;
	rangeDays.forEach((date, i) => {
		const plan = planByWeekday[weekdayOf(date)] as Plan | undefined;
		const trail = i === TRAIL_INDEX;
		if (plan === undefined && !trail) {
			return;
		}

		const base = plan ?? { type: "trail" as const, rule: "Trail", distanceKm: 12.2, paceSPerKm: 402, avgHrBpm: 156, z4Min: 6, basis: "peak" as const };
		if (base.type === "longZ2") {
			longRuns += 1;
		}

		// Two long runs the day went wrong on: over the 130 bpm ceiling, so the group shows flagged runs and their exclusion.
		const hot = base.type === "longZ2" && (longRuns === 3 || longRuns === 9);
		const fitness = i / 89;
		const pace = base.paceSPerKm - 8 * fitness + noise(5);
		const distanceKm = round(base.distanceKm * (1 + noise(0.12)), 2);
		const avgHr = round(base.avgHrBpm + 2 * fitness + noise(3) + (hot ? 12 : 0), 0);
		const power = round(255 - (pace - 296) * 0.5 + noise(6), 0);
		built.push({
			type: base.type,
			basis: base.basis,
			route: base.route ?? null,
			session: {
				activityId: 9000 + i,
				date,
				typeKey: base.type === "trail" ? "trail_running" : "running",
				workoutRule: base.rule,
				hrSource: "strap",
				hrSourceFlagged: false,
				distanceKm,
				durationS: round(distanceKm * pace, 0),
				avgPaceSPerKm: round(pace),
				fastest1kS: round(pace - 22 + noise(6)),
				fastest5kS: round((pace - 14) * 5 + noise(12)),
				avgHrBpm: avgHr,
				maxHrBpm: round(avgHr + 22 + noise(6), 0),
				z4Min: round(Math.max(0, base.z4Min + noise(5))),
				avgRespiration: round(31 + noise(3)),
				avgPowerW: power,
				wPerBpm: round(power / avgHr, 2),
				decouplingPercent: round(3 - 4 * fitness + noise(2)),
				cadenceLockExcludedMin: null,
				z2ComplianceFlag: hot ? `planned Z2, avg HR ${avgHr} bpm (limit 130)` : null,
				trainingLoad: round(60 + distanceKm * 4 + noise(10)),
			},
		});
	});

	return built;
}

/** Every invented run of the default range with its workout type, in date order. */
export const runSessions = buildSessions();

const WINDOW = 3;

function delta(first: readonly RunComparisonSessionDto[], last: readonly RunComparisonSessionDto[], pick: (session: RunComparisonSessionDto) => number | null): number | null {
	const before = mean(first.map(pick), 3);
	const after = mean(last.map(pick), 3);
	return before === null || after === null ? null : round(after - before, 2);
}

function deltasOf(sessions: readonly RunComparisonSessionDto[]): RunComparisonDeltaDto | null {
	// Flagged planned-Z2 runs keep their row but never enter the deltas (the server excludes them the same way).
	const eligible = sessions.filter((s) => s.z2ComplianceFlag === null);
	if (eligible.length < 2 * WINDOW) {
		return null;
	}

	const first = eligible.slice(0, WINDOW);
	const last = eligible.slice(-WINDOW);
	return {
		windowSize: WINDOW,
		firstFrom: first[0].date,
		firstTo: first[WINDOW - 1].date,
		lastFrom: last[0].date,
		lastTo: last[WINDOW - 1].date,
		avgPaceSPerKm: delta(first, last, (s) => s.avgPaceSPerKm),
		fastest1kS: delta(first, last, (s) => s.fastest1kS),
		fastest5kS: delta(first, last, (s) => s.fastest5kS),
		avgHrBpm: delta(first, last, (s) => s.avgHrBpm),
		maxHrBpm: delta(first, last, (s) => s.maxHrBpm),
		z4Min: delta(first, last, (s) => s.z4Min),
		avgRespiration: delta(first, last, (s) => s.avgRespiration),
		avgPowerW: delta(first, last, (s) => s.avgPowerW),
		wPerBpm: delta(first, last, (s) => s.wPerBpm),
		trainingLoad: delta(first, last, (s) => s.trainingLoad),
	};
}

const verdicts: Readonly<Partial<Record<string, Pick<RunWorkoutGroupDto, "verdict" | "verdictSummary">>>> = {
	threshold: { verdict: "improving", verdictSummary: "Fastest 1 km is quicker at a similar max HR." },
	intervals: { verdict: "mixed", verdictSummary: "Pace is quicker but the time in zone 4 fell." },
	longZ2: { verdict: "easierAtSlowerPace", verdictSummary: "Heart rate is lower although the pace is slower." },
	"Midweek hills": { verdict: "mixed", verdictSummary: "Pace holds while the heart rate drifts up." },
};

function group(type: WorkoutType, route: string | null = null): RunWorkoutGroupDto {
	const entries = runSessions.filter((entry) => entry.type === type && entry.route === route);
	const sessions = entries.map((entry) => entry.session);
	return { workoutType: type, route, basis: entries[0].basis, sessions, deltas: deltasOf(sessions), ...(verdicts[route ?? type] ?? { verdict: "insufficientData", verdictSummary: null }) };
}

/** `GET /api/runs/comparisons`: one group per workout type with at least one run, the long runs split per route with the unrouted group first. */
export const runComparisons: RunComparisonsResponse = {
	from: defaultRange.from,
	to: defaultRange.to,
	totalRuns: runSessions.length,
	groups: (["threshold", "intervals", "longZ2", "trail"] as const).flatMap((type) => (type === "longZ2" ? [group(type), group(type, "Midweek hills")] : [group(type)])),
};

/** `GET /api/runs/comparisons` in the `empty` scenario. */
export const runComparisonsEmpty: RunComparisonsResponse = { from: defaultRange.from, to: defaultRange.to, totalRuns: 0, groups: [] };
