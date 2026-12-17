import { describe, expect, it } from "vitest";
import { emptyDay } from "./testFixtures";
import { familyFor, metricsOf, wellnessFamilies } from "./wellnessFamilies";

describe("wellnessFamilies", () => {
	it("draws the load balance as three target-band lines and the acute load on its optimal band, never bars", () => {
		const load = wellnessFamilies.find((family) => family.id === "load");

		expect(load?.charts.map((chart) => chart.title)).toEqual(["Anaerobic", "High aerobic", "Low aerobic", "Acute load"]);
		const series = load?.charts.flatMap((chart) => chart.series) ?? [];
		expect(series.map((s) => [s.key, s.label, s.color, s.kind])).toEqual([
			["loadAnaerobic", "Anaerobic", 4, "line"],
			["loadAerobicHigh", "High aerobic", 3, "line"],
			["loadAerobicLow", "Low aerobic", 2, "line"],
			["acuteLoad", "Acute load", 1, "line"],
		]);
		expect(series[3].dots).toBe(true);
		const ranges = load?.charts.flatMap((chart) => (chart.ranges ?? []).map((r) => [r.label, r.low, r.high, r.tone]));
		expect(ranges).toEqual([
			["Target range", "loadAnaerobicTargetMin", "loadAnaerobicTargetMax", "good"],
			["Target range", "loadAerobicHighTargetMin", "loadAerobicHighTargetMax", "good"],
			["Target range", "loadAerobicLowTargetMin", "loadAerobicLowTargetMax", "good"],
			["Optimal range", "acuteLoadOptimalMin", "acuteLoadOptimalMax", "good"],
		]);
	});

	it("draws the HRV chart as status dots, a 7-day line, a balanced band and a dashed low threshold", () => {
		const chart = wellnessFamilies.find((family) => family.id === "recovery")?.charts[0];

		expect(chart?.series.map((s) => [s.key, s.label, s.kind, s.dashed ?? false, s.status?.source])).toEqual([
			["hrvLastNightMs", "Overnight HRV", "point", false, "hrvStatus"],
			["hrv7dAvgMs", "7-day average", "line", false, undefined],
			["hrvBaselineLowUpperMs", "Low threshold", "line", true, undefined],
		]);
		expect(chart?.series[0].status?.tone("BALANCED")).toBe("good");
		expect(chart?.series[0].status?.label("BALANCED")).toBe("Balanced");
		expect(chart?.ranges?.map((r) => [r.label, r.low, r.high, r.tone])).toEqual([["Balanced range", "hrvBaselineBalancedLowMs", "hrvBaselineBalancedUpperMs", "neutral"]]);
	});

	it("keeps each range key distinct from every series key and range end of its chart", () => {
		for (const chart of wellnessFamilies.flatMap((family) => family.charts)) {
			const owned = [...chart.series.map((s) => s.key), ...(chart.ranges ?? []).flatMap((r) => [r.low, r.high])];
			expect((chart.ranges ?? []).filter((r) => owned.includes(r.key))).toEqual([]);
		}
	});

	it("requests the columns, then every range end, series and status source once", () => {
		const load = metricsOf(familyFor("load"));

		expect(load.slice(0, 8)).toEqual(["loadAnaerobic", "loadAerobicHigh", "loadAerobicLow", "loadBalanceFeedback", "acuteLoad", "chronicLoad", "acwrStatus", "loadAnaerobicTargetMin"]);
		expect(load).toEqual(expect.arrayContaining(["loadAerobicLowTargetMax", "loadAerobicHighTargetMin", "loadAerobicHighTargetMax", "loadAnaerobicTargetMin", "loadAnaerobicTargetMax", "acuteLoadOptimalMin", "acuteLoadOptimalMax"]));
		expect(new Set(load).size).toBe(load.length);
		expect(metricsOf(familyFor("recovery"))).toEqual(expect.arrayContaining(["hrvStatus", "hrvBaselineLowUpperMs", "hrvBaselineBalancedLowMs", "hrvBaselineBalancedUpperMs"]));
		expect(metricsOf(familyFor("vo2"))).toEqual(["vo2Max", "fitnessAge", "acwr", "trainingStatus", "fitnessTrend"]);
	});

	it("draws the ACWR optimal band from 0.8 to 1.5, Garmin's thresholds, never 1.3", () => {
		const chart = familyFor("vo2").charts[0];

		expect(chart.references?.({ shortSleepHours: null })).toEqual([{ kind: "band", from: 0.8, to: 1.5, label: "Optimal", tone: "good" }]);
	});

	it("draws the short sleep line only with a known threshold", () => {
		const chart = familyFor("sleep").charts[0];

		expect(chart.references?.({ shortSleepHours: 6 })).toEqual([{ kind: "line", value: 6, label: "Short sleep" }]);
		expect(chart.references?.({ shortSleepHours: null })).toEqual([]);
	});

	it("draws discrete days as bars, side by side", () => {
		const kinds = (family: string, title: string) =>
			familyFor(family)
				.charts.find((chart) => chart.title === title)
				?.series.map((s) => [s.key, s.kind, s.stack]);

		expect(kinds("acclimation", "Acclimation")).toEqual([
			["heatAcclimationPercent", "bar", undefined],
			["altitudeAcclimationPercent", "bar", undefined],
		]);
		expect(kinds("activity", "Fluids")).toEqual([
			["hydrationMl", "line", undefined],
			["sweatLossMl", "bar", undefined],
		]);
	});

	it("draws Max HR as muted points under a 7-day peak line, with a complete-day whole-bpm headline", () => {
		const chart = familyFor("vitals").charts.find((c) => c.title === "Maximum heart rate");

		expect(chart?.series.map((s) => [s.key, s.source, s.kind, s.color, s.muted ?? false, s.trailingMax])).toEqual([
			["maxHrBpm", "maxHrBpm", "point", 5, true, undefined],
			["maxHrPeak7", "maxHrBpm", "line", 5, false, 7],
		]);
		expect(chart?.completeDaysOnly).toBe(true);
		expect(chart?.headlineAvgDecimals).toBe(0);
		expect(metricsOf(familyFor("vitals")).filter((key) => key.startsWith("maxHr"))).toEqual(["maxHrBpm"]);
	});

	it("moves the Drained body battery series off the green next to the teal Charged", () => {
		const battery = familyFor("recovery").charts.find((chart) => chart.title === "Body battery");

		expect(battery?.series.map((s) => [s.label, s.color])).toEqual([
			["Charged", 2],
			["Drained", 3],
		]);
	});

	it("plots Active energy alone, with the basal median as a note, and a steps 7-day mean from the steps column", () => {
		const charts = familyFor("activity").charts;
		const energy = charts.find((chart) => chart.title === "Energy");
		const steps = charts.find((chart) => chart.title === "Steps");

		expect(energy?.series.map((s) => s.key)).toEqual(["activeKcal"]);
		const days = [1700, null, 1900, 1712].map((bmrKcal, index) => ({ ...emptyDay(`2026-11-1${index}`), bmrKcal }));
		expect(energy?.note?.(days)).toBe("Basal median 1,712 kcal");
		expect(energy?.note?.([emptyDay("2026-11-10")])).toBeNull();
		expect(steps?.series.map((s) => [s.key, s.source, s.kind, s.color, s.trailingMean, s.label])).toEqual([
			["steps", "steps", "bar", 1, undefined, "Steps"],
			["stepsMean7", "steps", "line", 4, 7, "7-day mean"],
		]);
		expect(metricsOf(familyFor("activity")).filter((key) => key.startsWith("steps"))).toEqual(["steps"]);
		expect(metricsOf(familyFor("activity"))).toContain("bmrKcal");
	});

	it("gives the Hydration series hideWhenZero and the HRV chart the full width", () => {
		expect(
			familyFor("activity")
				.charts.find((chart) => chart.title === "Fluids")
				?.series.map((s) => [s.key, s.hideWhenZero ?? false]),
		).toEqual([
			["hydrationMl", true],
			["sweatLossMl", false],
		]);
		expect(wellnessFamilies.flatMap((family) => family.charts.filter((chart) => chart.wide === true).map((chart) => chart.title))).toEqual(["Heart rate variability"]);
		expect(familyFor("acclimation").zeroIsEmpty).toBe(true);
	});

	it("gives every table column a short header and the unit apart from it", () => {
		const columns = (id: string) => familyFor(id).columns.map((column) => `${column.header}|${column.unit ?? ""}`);

		expect(columns("vo2")).toEqual(["VO2 max|ml/kg/min", "Fitness age|years", "ACWR|ratio", "Status|", "Trend|"]);
		expect(columns("load")).toEqual(["Anaer|load", "High aer|load", "Low aer|load", "Focus|", "Acute|load", "Chronic|load", "ACWR|"]);
		expect(columns("recovery")).toEqual(["HRV|ms", "7d avg|ms", "HRV status|", "Readiness|score", "Recovery|h", "RHR|bpm", "Batt +|points", "Batt \u2212|points"]);
		expect(columns("sleep")).toEqual(["Score|score", "Sleep|h m", "Deep|%", "REM|%", "Stress|score"]);
		expect(columns("vitals")).toEqual(["Sys|mmHg", "Dia|mmHg", "Max HR|bpm", "SpO2 avg|%", "SpO2 low|%", "SpO2 sleep|%", "Resp wake|brpm", "Resp sleep|brpm", "Stress|score"]);
		expect(columns("acclimation")).toEqual(["Heat|%", "Altitude|%"]);
		expect(columns("activity")).toEqual(["Steps|steps", "Vigorous|min", "Active|kcal", "Basal|kcal", "Hydration|ml", "Sweat|ml"]);
	});
});
