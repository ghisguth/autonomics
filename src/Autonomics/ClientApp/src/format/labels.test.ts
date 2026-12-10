import { describe, expect, it } from "vitest";
import { fitnessTrendLabel, fitnessTrendTone, hrvStatusLabel, hrvStatusTone, trainingStatusLabel, trainingStatusTone } from "./labels";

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

	it.each([
		["BALANCED", "good", "Balanced"],
		["UNBALANCED", "caution", "Unbalanced"],
		["LOW", "bad", "Low"],
		["POOR", "bad", "Poor"],
		["SOMETHING_NEW", "neutral", "SOMETHING_NEW"],
	])("reads HRV status %s as %s, labelled %s", (status, tone, label) => {
		expect(hrvStatusTone(status)).toBe(tone);
		expect(hrvStatusLabel(status)).toBe(label);
	});

	it.each(["constructor", "toString", "__proto__", "hasOwnProperty"])("reads the prototype key %s as an unknown HRV status", (status) => {
		expect(hrvStatusTone(status)).toBe("neutral");
		expect(hrvStatusLabel(status)).toBe(status);
	});

	it.each([
		[5, "good"],
		[6, "good"],
		[4, "good"],
		[3, "neutral"],
		[7, "neutral"],
		[0, "neutral"],
		[1, "neutral"],
		[8, "caution"],
		[9, "caution"],
		[2, "bad"],
		[10, "neutral"],
	])("tones training status %d as %s", (code, tone) => {
		expect(trainingStatusTone(code)).toBe(tone);
	});

	it.each([
		[3, "good"],
		[2, "neutral"],
		[1, "caution"],
		[4, "neutral"],
	])("tones fitness trend %d as %s", (code, tone) => {
		expect(fitnessTrendTone(code)).toBe(tone);
	});
});
