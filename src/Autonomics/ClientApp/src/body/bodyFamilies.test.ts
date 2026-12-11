import { describe, expect, it } from "vitest";
import { bodyFamilies, fatMassKg } from "./bodyFamilies";
import { emptyReading } from "./testFixtures";

const reading = (weightKg: number | null, fatFreeKg: number | null) => ({ ...emptyReading("scale", "2026-11-10 07:05:00"), weightKg, fatFreeKg });
const family = (id: string) => bodyFamilies.find((candidate) => candidate.id === id)!;

describe("fatMassKg", () => {
	it("is the weight minus the fat-free mass, rounded to 0.01", () => {
		expect(fatMassKg(reading(80.4, 64.1))).toBe(16.3);
		expect(fatMassKg(reading(80.4, 80.4))).toBe(0);
	});

	it("is null when a value is missing or the difference is negative", () => {
		expect(fatMassKg(reading(null, 64.1))).toBeNull();
		expect(fatMassKg(reading(80.4, null))).toBeNull();
		expect(fatMassKg(reading(60, 64.1))).toBeNull();
	});
});

describe("bodyFamilies charts", () => {
	it("lists the scale charts in order with their flags", () => {
		const charts = family("scale").charts;

		expect(charts.map((chart) => [chart.title, chart.unit, chart.compact === true, chart.lastOfDay === true])).toEqual([
			["Weight", "kg", false, false],
			["Mass", "kg", false, true],
			["Body fat", "%", true, false],
			["Skeletal muscle", "%", true, false],
			["Body water", "%", true, false],
		]);
		expect(charts[0].series.map((s) => [s.label, s.connect === true, s.dots === true, s.thin === true])).toEqual([
			["Weight", true, true, true],
			["Trend", true, false, false],
		]);
		expect(charts[2].series.map((s) => [s.connect, s.dots, s.thin])).toEqual([[true, true, true]]);
	});

	it("stacks the fat mass first, on the baseline, and the fat-free mass on top", () => {
		const mass = family("scale").charts[1];

		expect(mass.series.map((s) => [s.label, s.kind, s.stack])).toEqual([
			["Fat mass", "bar", "mass"],
			["Fat-free mass", "bar", "mass"],
		]);
	});

	it("lists ten compact tape charts, the sides of a limb on one axis", () => {
		const charts = family("tape").charts;

		expect(charts.map((chart) => chart.title)).toEqual(["Neck", "Shoulder", "Chest", "Waist", "Abdomen", "Hip", "Biceps", "Thigh", "Calf", "Waist-hip ratio"]);
		expect(charts.every((chart) => chart.compact === true && chart.series.every((s) => s.connect === true && s.dots === true && s.thin === true))).toBe(true);
		expect(charts.filter((chart) => chart.series.length === 2).map((chart) => chart.series.map((s) => s.label))).toEqual([
			["Left", "Right"],
			["Left", "Right"],
			["Left", "Right"],
		]);
	});
});
