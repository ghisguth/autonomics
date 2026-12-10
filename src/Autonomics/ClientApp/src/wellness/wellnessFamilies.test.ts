import { describe, expect, it } from "vitest";
import { wellnessFamilies } from "./wellnessFamilies";

describe("wellnessFamilies", () => {
	it("draws the load balance as three lines, never bars", () => {
		const load = wellnessFamilies.find((family) => family.id === "load");

		const series = load?.charts.flatMap((chart) => chart.series) ?? [];
		expect(series.map((s) => s.label)).toEqual(["Aerobic low", "Aerobic high", "Anaerobic"]);
		expect(series.map((s) => s.kind)).toEqual(["line", "line", "line"]);
	});
});
