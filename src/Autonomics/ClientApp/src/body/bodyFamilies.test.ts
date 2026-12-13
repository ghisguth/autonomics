import { describe, expect, it } from "vitest";
import { bodyFamilies, fatMassKg, noTargets } from "./bodyFamilies";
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

		expect(charts.map((chart) => [chart.title, chart.unit, chart.compact === true])).toEqual([
			["Weight", "kg", false],
			["Fat-free mass", "kg", false],
			["Fat mass", "kg", false],
			["Body fat", "%", true],
			["Skeletal muscle", "%", true],
			["Body water", "%", true],
		]);
		expect(charts[0].series.map((s) => [s.label, s.connect === true, s.dots === true, s.thin === true])).toEqual([
			["Weight", true, true, true],
			["Trend", true, false, false],
		]);
		expect(charts[3].series.map((s) => [s.connect, s.dots, s.thin])).toEqual([[true, true, true]]);
	});

	it("draws fat-free mass and fat mass as thin dotted lines, not stacked bars", () => {
		const [, lean, fat] = family("scale").charts;

		expect([...lean.series, ...fat.series].map((s) => [s.label, s.color, s.kind, s.stack, s.connect, s.dots, s.thin])).toEqual([
			["Fat-free mass", 4, "line", undefined, true, true, true],
			["Fat mass", 5, "line", undefined, true, true, true],
		]);
		expect(fat.series[0].value(reading(80.4, 65.7))).toBeCloseTo(14.7);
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

describe("scale chart targets", () => {
	const charts = family("scale").charts;

	it("draws the weight band between both bounds", () => {
		expect(charts[0].references!({ weightMinKg: 70, weightMaxKg: 75, leanMassFloorKg: null })).toEqual([{ kind: "band", from: 70, to: 75, label: "Weight band", tone: "good" }]);
	});

	it("draws a lone or equal bound as a line", () => {
		expect(charts[0].references!({ weightMinKg: 70, weightMaxKg: null, leanMassFloorKg: null })).toEqual([{ kind: "line", value: 70, label: "Weight band low" }]);
		expect(charts[0].references!({ weightMinKg: null, weightMaxKg: 75, leanMassFloorKg: null })).toEqual([{ kind: "line", value: 75, label: "Weight band high" }]);
		expect(charts[0].references!({ weightMinKg: 72, weightMaxKg: 72, leanMassFloorKg: null })).toEqual([{ kind: "line", value: 72, label: "Weight band" }]);
	});

	it("draws the lean-mass floor on the fat-free mass chart only", () => {
		expect(charts[1].references!({ weightMinKg: null, weightMaxKg: null, leanMassFloorKg: 58 })).toEqual([{ kind: "line", value: 58, label: "Lean mass floor" }]);
		expect(charts[0].references!(noTargets)).toEqual([]);
		expect(charts[1].references!(noTargets)).toEqual([]);
		expect(bodyFamilies.flatMap((tab) => tab.charts.filter((chart) => chart.references !== undefined).map((chart) => chart.title))).toEqual(["Weight", "Fat-free mass"]);
	});
});

describe("bodyFamilies columns", () => {
	it("gives the tape columns short headers with the unit apart", () => {
		expect(family("tape").columns.map((column) => [column.header, column.unit])).toEqual([
			["Neck", "cm"],
			["Shoulder", "cm"],
			["Chest", "cm"],
			["Waist", "cm"],
			["Abdomen", "cm"],
			["Hip", "cm"],
			["Biceps L", "cm"],
			["Biceps R", "cm"],
			["Thigh L", "cm"],
			["Thigh R", "cm"],
			["Calf L", "cm"],
			["Calf R", "cm"],
			["Waist-hip", "ratio"],
		]);
	});

	it("keeps no bracketed unit in any header", () => {
		const headers = bodyFamilies.flatMap((candidate) => candidate.columns.map((column) => column.header));

		expect(headers.filter((header) => header.includes("("))).toEqual([]);
		expect(
			family("scale")
				.columns.slice(0, 2)
				.map((column) => [column.header, column.unit]),
		).toEqual([
			["Weight", "kg"],
			["BMI", "kg/m²"],
		]);
	});
});
