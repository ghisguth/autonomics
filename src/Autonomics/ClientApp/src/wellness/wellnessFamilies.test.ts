import { describe, expect, it } from "vitest";
import { familyFor, metricsOf, wellnessFamilies } from "./wellnessFamilies";

describe("wellnessFamilies", () => {
	it("draws the load balance as three target-band lines and the acute load on its optimal band, never bars", () => {
		const load = wellnessFamilies.find((family) => family.id === "load");

		expect(load?.charts.map((chart) => chart.title)).toEqual(["Aerobic low", "Aerobic high", "Anaerobic", "Acute load"]);
		const series = load?.charts.flatMap((chart) => chart.series) ?? [];
		expect(series.map((s) => [s.key, s.label, s.color, s.kind])).toEqual([
			["loadAerobicLow", "Aerobic low", 1, "line"],
			["loadAerobicHigh", "Aerobic high", 2, "line"],
			["loadAnaerobic", "Anaerobic", 3, "line"],
			["acuteLoad", "Acute load", 1, "line"],
		]);
		expect(series[3].dots).toBe(true);
		const ranges = load?.charts.flatMap((chart) => (chart.ranges ?? []).map((r) => [r.label, r.low, r.high, r.tone]));
		expect(ranges).toEqual([
			["Target range", "loadAerobicLowTargetMin", "loadAerobicLowTargetMax", "good"],
			["Target range", "loadAerobicHighTargetMin", "loadAerobicHighTargetMax", "good"],
			["Target range", "loadAnaerobicTargetMin", "loadAnaerobicTargetMax", "good"],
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

		expect(load.slice(0, 8)).toEqual(["loadAerobicLow", "loadAerobicHigh", "loadAnaerobic", "loadBalanceFeedback", "acuteLoad", "chronicLoad", "acwrStatus", "loadAerobicLowTargetMin"]);
		expect(load).toEqual(expect.arrayContaining(["loadAerobicLowTargetMax", "loadAerobicHighTargetMin", "loadAerobicHighTargetMax", "loadAnaerobicTargetMin", "loadAnaerobicTargetMax", "acuteLoadOptimalMin", "acuteLoadOptimalMax"]));
		expect(new Set(load).size).toBe(load.length);
		expect(metricsOf(familyFor("recovery"))).toEqual(expect.arrayContaining(["hrvStatus", "hrvBaselineLowUpperMs", "hrvBaselineBalancedLowMs", "hrvBaselineBalancedUpperMs"]));
		expect(metricsOf(familyFor("vo2"))).toEqual(["vo2Max", "fitnessAge", "acwr", "trainingStatus", "fitnessTrend"]);
	});
});
