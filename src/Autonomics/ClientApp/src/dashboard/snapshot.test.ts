import { describe, expect, it } from "vitest";
import { emptyDay } from "../wellness/testFixtures";
import type { DailyWellnessDto, Vo2TrendDto } from "../api/types";
import { group as runGroup, session as runSession } from "../runs/testFixtures";
import { routine, session as strengthSession } from "../strength/testFixtures";
import { acuteSnapshot, activitiesOn, loadFocus, loadFocusScale, runsInWindow, SNAPSHOT_METRICS, snapshotWindows, stepsCompliance, strengthInWindow, vo2Snapshot } from "./snapshot";

const day = (date: string, overrides: Partial<DailyWellnessDto> = {}): DailyWellnessDto => ({ ...emptyDay(date), ...overrides });

describe("snapshotWindows", () => {
	it("anchors every window at the range end, whatever the range length", () => {
		expect(snapshotWindows({ from: "2026-11-10", to: "2026-11-18" })).toEqual({
			wellness: { from: "2026-08-21", to: "2026-11-18" },
			acute: { from: "2026-10-22", to: "2026-11-18" },
			week: { from: "2026-11-12", to: "2026-11-18" },
			activity: { from: "2026-11-10", to: "2026-11-18" },
		});
	});

	it("reads the activities from the earlier of the range start and six days before its end, so a 90-day range shares the pages' reads", () => {
		expect(snapshotWindows({ from: "2026-08-21", to: "2026-11-18" }).activity).toEqual({ from: "2026-08-21", to: "2026-11-18" });
		expect(snapshotWindows({ from: "2026-11-18", to: "2026-11-18" }).activity).toEqual({ from: "2026-11-12", to: "2026-11-18" });
	});

	it("asks for the one metric list the tiles read", () => {
		expect(SNAPSHOT_METRICS).toContain("vo2Max");
		expect(SNAPSHOT_METRICS).toContain("acuteLoadOptimalMax");
		expect(new Set(SNAPSHOT_METRICS).size).toBe(SNAPSHOT_METRICS.length);
		expect(SNAPSHOT_METRICS).toContain("steps");
		expect(SNAPSHOT_METRICS).toContain("stepGoal");
		expect(SNAPSHOT_METRICS).toHaveLength(19);
	});
});

describe("stepsCompliance", () => {
	const span = { from: "2026-11-06", to: "2026-11-12" };

	it("judges each day against its own goal, never another day's", () => {
		const compliance = stepsCompliance([day("2026-11-11", { steps: 9500, stepGoal: 9000 }), day("2026-11-10", { steps: 10500, stepGoal: 12000 })], span);

		// Day 1 met its own goal (9500 >= 9000) and would still meet day 2's; day 2 missed its own (10500 < 12000) but
		// would meet day 1's: judging either day against the other's goal flips exactly one of the two.
		expect(compliance).not.toBeNull();
		expect(compliance!.met).toBe(1);
		expect(compliance!.judged).toBe(2);
		expect(compliance!.days.map((judged) => [judged.date, judged.steps, judged.stepGoal, judged.met])).toEqual([
			["2026-11-10", 10500, 12000, false],
			["2026-11-11", 9500, 9000, true],
		]);
		expect(compliance!.latest).toMatchObject({ date: "2026-11-11", steps: 9500, stepGoal: 9000 });
	});

	it("skips the days without a verdict and the days outside the span", () => {
		const compliance = stepsCompliance(
			[
				day("2026-11-05", { steps: 20000, stepGoal: 9000 }),
				day("2026-11-07", { steps: 9500, stepGoal: null }),
				day("2026-11-08", { steps: 9500, stepGoal: 0 }),
				day("2026-11-09", { steps: null, stepGoal: 9000 }),
				day("2026-11-10", { steps: 9000, stepGoal: 9000 }),
				day("2026-11-13", { steps: 20000, stepGoal: 9000 }),
			],
			span,
		);

		expect(compliance!.days.map((judged) => judged.met)).toEqual([null, null, null, true]);
		expect(compliance!.met).toBe(1);
		expect(compliance!.judged).toBe(1);
	});

	it("is nothing when no day has a verdict", () => {
		expect(stepsCompliance([day("2026-11-10", { steps: 9500, stepGoal: null }), day("2026-11-11", { steps: null, stepGoal: 9000 })], span)).toBeNull();
		expect(stepsCompliance([day("2026-11-10")], span)).toBeNull();
		expect(stepsCompliance([], span)).toBeNull();
	});
});

describe("vo2Snapshot", () => {
	const trend: Vo2TrendDto = {
		days: [
			{ date: "2026-11-10", vo2Max: 51, rollingMean: 50.9, slope: 0.1 },
			{ date: "2026-11-17", vo2Max: null, rollingMean: 51.4, slope: 0 },
		],
		phases: [
			{ kind: "improvement", start: "2026-10-01", end: "2026-11-12", days: 43, startMean: 50, endMean: 51, change: 1, loadAerobicHighAvg: null, loadAerobicLowAvg: null, stressAvg: null, hrvLastNightMsAvg: null },
			{ kind: "plateau", start: "2026-11-13", end: "2026-11-30", days: 18, startMean: 51, endMean: 51.4, change: 0.4, loadAerobicHighAvg: null, loadAerobicLowAvg: null, stressAvg: null, hrvLastNightMsAvg: null },
		],
	};

	it("takes the latest measured value and the phase that holds the latest trend day", () => {
		const days = [day("2026-11-10", { vo2Max: 51 }), day("2026-11-14", { vo2Max: 51.6 }), day("2026-11-17")];

		expect(vo2Snapshot(days, trend)).toEqual({ value: 51.6, date: "2026-11-14", phase: { tone: "neutral", label: "Plateau" } });
	});

	it("has no phase when no phase holds that day, and nothing without a measured value", () => {
		expect(vo2Snapshot([day("2026-11-10", { vo2Max: 51 })], { ...trend, phases: [] })?.phase).toBeNull();
		expect(vo2Snapshot([day("2026-11-10", { vo2Max: 51 })], null)?.phase).toBeNull();
		expect(vo2Snapshot([day("2026-11-10"), day("2026-11-11")], trend)).toBeNull();
	});
});

describe("load bars", () => {
	it("scales a day's bars to 1.1 times the largest value or target maximum, returning 1 when not positive", () => {
		expect(
			loadFocusScale([
				{ value: 100, targetMax: 200 },
				{ value: 300, targetMax: null },
			]),
		).toBeCloseTo(330);
		expect(
			loadFocusScale([
				{ value: 100, targetMax: 400 },
				{ value: 300, targetMax: 200 },
			]),
		).toBeCloseTo(440);
		expect(loadFocusScale([{ value: 0, targetMax: null }])).toBe(1);
		expect(loadFocusScale([{ value: -5, targetMax: -1 }])).toBe(1);
		expect(loadFocusScale([])).toBe(1);
	});

	it("reads the feedback of the latest day that has one and the bars of the latest day that has a load", () => {
		const days = [
			day("2026-11-10", { loadBalanceFeedback: "BALANCED", loadAerobicLow: 100 }),
			day("2026-11-14", {
				loadBalanceFeedback: "AEROBIC_LOW_FOCUS",
				loadAerobicLow: 190,
				loadAerobicHigh: 130,
				loadAnaerobic: 30,
				loadAerobicLowTargetMin: 140,
				loadAerobicLowTargetMax: 280,
				loadAnaerobicTargetMin: 20,
				loadAnaerobicTargetMax: 25,
			}),
			day("2026-11-16", { loadAerobicLow: 90, loadAerobicHigh: null, loadAnaerobic: 5 }),
		];

		const focus = loadFocus(days);

		expect(focus?.feedback).toBe("AEROBIC_LOW_FOCUS");
		expect(focus?.date).toBe("2026-11-16");
		expect(focus?.bars.map((bar) => [bar.label, bar.value, bar.target, bar.fill])).toEqual([
			["Anaerobic", 5, null, "bg-chart-4"],
			["Low aerobic", 90, null, "bg-chart-2"],
		]);
	});

	it("uses one shared scale of 1.1 times the largest value or target maximum, with missing target maxes contributing 0", () => {
		const focus = loadFocus([
			day("2026-11-14", {
				loadBalanceFeedback: "BALANCED",
				loadAerobicLow: 190,
				loadAerobicHigh: 130,
				loadAnaerobic: 30,
				loadAerobicLowTargetMin: 140,
				loadAerobicLowTargetMax: 280,
				loadAerobicHighTargetMin: 100,
				loadAerobicHighTargetMax: null,
				loadAnaerobicTargetMin: 20,
				loadAnaerobicTargetMax: 25,
			}),
		]);

		expect(focus?.bars.map((bar) => [bar.label, bar.target, bar.fill])).toEqual([
			["Anaerobic", { min: 20, max: 25 }, "bg-chart-4"],
			["High aerobic", null, "bg-chart-3"],
			["Low aerobic", { min: 140, max: 280 }, "bg-chart-2"],
		]);
		for (const bar of focus!.bars) {
			expect(bar.scale).toBeCloseTo(1.1 * 280);
		}
	});

	// passes-at-base: guards the scale fallback of 1 when all values and targets are zero or missing
	it("returns a scale of 1 when every value and target maximum is zero or missing", () => {
		const focus = loadFocus([
			day("2026-11-14", {
				loadBalanceFeedback: "BALANCED",
				loadAerobicLow: 0,
				loadAerobicHigh: null,
				loadAnaerobic: null,
				loadAerobicLowTargetMin: 0,
				loadAerobicLowTargetMax: 0,
			}),
		]);

		expect(focus?.bars).toHaveLength(1);
		expect(focus?.bars[0].scale).toBe(1);
	});

	// passes-at-base: guards feedback-only days producing no bars and a null date
	it("returns feedback with empty bars and null date when no day has load values", () => {
		expect(loadFocus([day("2026-11-14", { loadBalanceFeedback: "BALANCED" })])).toEqual({
			feedback: "BALANCED",
			date: null,
			bars: [],
		});
	});

	it("is nothing without a feedback and without a load", () => {
		expect(loadFocus([day("2026-11-10"), day("2026-11-11", { acwr: 1 })])).toBeNull();
	});
});

describe("acuteSnapshot", () => {
	it("takes the latest day with an acute load, with its chronic load, ACWR and status", () => {
		const days = [day("2026-11-10", { acuteLoad: 300 }), day("2026-11-16", { acuteLoad: 343, chronicLoad: 385, acwr: 0.891, acwrStatus: "OPTIMAL" }), day("2026-11-17", { acwr: 1 })];

		expect(acuteSnapshot(days)).toEqual({ date: "2026-11-16", acute: 343, chronic: 385, acwr: 0.891, status: "OPTIMAL" });
		expect(acuteSnapshot([day("2026-11-17", { acwr: 1 })])).toBeNull();
	});
});

describe("the last 7 days", () => {
	const runs = {
		from: "2026-10-01",
		to: "2026-11-18",
		totalRuns: 4,
		groups: [
			runGroup({
				sessions: [
					runSession({ activityId: 1, date: "2026-11-11", distanceKm: 5 }),
					runSession({ activityId: 2, date: "2026-11-12", distanceKm: 8.4, workoutRule: "Threshold" }),
					runSession({ activityId: 3, date: "2026-11-18", distanceKm: null }),
				],
			}),
			runGroup({ sessions: [runSession({ activityId: 4, date: "2026-11-18", distanceKm: 10.04, workoutRule: null })] }),
		],
	};
	const strength = {
		from: "2026-10-01",
		to: "2026-11-18",
		sessions: 3,
		spanDays: 30,
		sessionsPerWeek: 1,
		plannedSessionsPerWeek: 0,
		plannedSessions: 0,
		compliancePercent: null,
		totalTonnageKg: 1,
		setsPerWeek: 1,
		workMinutesPerWeek: 1,
		routines: [
			routine({ routine: "Full Body A", sessions: [strengthSession({ activityId: 5, date: "2026-11-12", sets: 18 }), strengthSession({ activityId: 6, date: "2026-11-18", sets: null })] }),
			routine({ routine: "Full Body B", sessions: [strengthSession({ activityId: 7, date: "2026-11-05", sets: 12 }), strengthSession({ activityId: 8, date: "2026-11-18", sets: 9 })] }),
		],
	};
	const week = { from: "2026-11-12", to: "2026-11-18" };

	it("counts the runs and sums their distance inside the window, a missing distance skipped", () => {
		const inWeek = runsInWindow(runs, week);
		expect(inWeek.count).toBe(3);
		expect(inWeek.km).toBeCloseTo(18.44);
		expect(runsInWindow(runs, { from: "2026-11-12", to: "2026-11-17" })).toEqual({ count: 1, km: 8.4 });
		expect(runsInWindow(runs, { from: "2026-11-01", to: "2026-11-02" })).toEqual({ count: 0, km: null });
	});

	it("counts the strength sessions and sums their sets, skipping a null and showing none when all are null", () => {
		expect(strengthInWindow(strength, week)).toEqual({ count: 3, sets: 27 });
		expect(strengthInWindow(strength, { from: "2026-11-18", to: "2026-11-18" })).toEqual({ count: 2, sets: 9 });
		expect(strengthInWindow({ ...strength, routines: [routine({ sessions: [strengthSession({ sets: null })] })] }, { from: "2026-10-05", to: "2026-10-05" })).toEqual({ count: 1, sets: null });
	});

	it("lists the activities of one day: a run by its workout rule (else Run) with its distance, a strength session by its routine with its sets", () => {
		expect(activitiesOn(runs, strength, "2026-11-18")).toEqual([
			{ name: "Run", detail: null },
			{ name: "Run", detail: "10.0 km" },
			{ name: "Full Body A", detail: null },
			{ name: "Full Body B", detail: "9 sets" },
		]);
		expect(activitiesOn(runs, strength, "2026-11-12")).toEqual([
			{ name: "Threshold", detail: "8.4 km" },
			{ name: "Full Body A", detail: "18 sets" },
		]);
		expect(activitiesOn(runs, strength, "2026-11-17")).toEqual([]);
		expect(activitiesOn(undefined, strength, "2026-11-12")).toEqual([{ name: "Full Body A", detail: "18 sets" }]);
	});
});
