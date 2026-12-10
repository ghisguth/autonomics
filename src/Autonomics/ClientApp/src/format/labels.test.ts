import { describe, expect, it } from "vitest";
import { fitnessTrendLabel, trainingStatusLabel } from "./labels";

describe("labels", () => {
	it.each([
		[0, "No Status"],
		[7, "Tapering"],
		[9, "Detraining"],
		[10, "Code 10"],
	])("decodes training status %d as %s", (code, label) => {
		expect(trainingStatusLabel(code)).toBe(label);
	});

	it.each([
		[1, "Declining"],
		[3, "Improving"],
		[4, "Code 4"],
	])("decodes fitness trend %d as %s", (code, label) => {
		expect(fitnessTrendLabel(code)).toBe(label);
	});
});
