import { describe, expect, it } from "vitest";
import { phaseBands } from "./phaseBands";
import { vo2Trend } from "./testFixtures";

describe("phaseBands", () => {
	it("tones a band by the kind of its phase, whatever the sign of the change", () => {
		const [improvement, decline] = vo2Trend.phases;

		const bands = phaseBands([improvement, { ...decline, change: 0.4 }, { ...improvement, kind: "plateau", change: -0.1 }]);

		expect(bands.map((band) => [band.label, band.tone])).toEqual([
			["Improvement", "good"],
			["Decline", "bad"],
			["Plateau", "neutral"],
		]);
		expect(bands[0]).toMatchObject({ from: "2026-10-20", to: "2026-11-11" });
	});
});
