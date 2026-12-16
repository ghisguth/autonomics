import { describe, expect, it } from "vitest";
import { acwrStatusLabel, acwrStatusTone, dayTagLabel, dayTagList, fitnessTrendLabel, fitnessTrendTone, hrSourceLabel, hrvStatusLabel, hrvStatusTone, loadBalanceFeedbackLabel, trainingStatusLabel, trainingStatusTone } from "./labels";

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

	it.each([
		["ANAEROBIC_SHORTAGE", "Anaerobic shortage"],
		["AEROBIC_HIGH_FOCUS", "High aerobic focus"],
		["AEROBIC_HIGH_SHORTAGE", "High aerobic shortage"],
		["AEROBIC_LOW_FOCUS", "Low aerobic focus"],
		["AEROBIC_LOW_SHORTAGE", "Low aerobic shortage"],
		["BALANCED", "Balanced"],
		["ABOVE_TARGETS", "Above targets"],
		["NEW_CODE_FROM_GARMIN", "New code from garmin"],
	])("reads the load focus %s as %s", (code, label) => {
		expect(loadBalanceFeedbackLabel(code)).toBe(label);
	});

	it.each([
		["constructor", "Constructor"],
		["toString", "Tostring"],
	])("falls back to text for the prototype key %s as a load focus", (code, label) => {
		expect(loadBalanceFeedbackLabel(code)).toBe(label);
	});

	it.each([
		["OPTIMAL", "good", "Optimal"],
		["HIGH", "caution", "High"],
		["VERY_HIGH", "bad", "Very high"],
		["LOW", "neutral", "Low"],
		["SOMETHING_NEW", "neutral", "Something new"],
		["constructor", "neutral", "Constructor"],
	])("reads ACWR status %s as %s, labelled %s", (status, tone, label) => {
		expect(acwrStatusTone(status)).toBe(tone);
		expect(acwrStatusLabel(status)).toBe(label);
	});

	it.each([
		["strap", "Strap"],
		["optical", "Optical"],
		["unknown", "Unknown"],
		["wrist", "wrist"],
		["constructor", "constructor"],
	])("labels the HR source %s as %s, passing the rest through", (source, label) => {
		expect(hrSourceLabel(source)).toBe(label);
	});

	it.each([
		["illness", "Illness"],
		["travel", "Travel"],
		["alcohol", "Alcohol"],
		["injury", "Injury"],
		["race", "Race"],
		["fast", "Fast"],
	] as const)("names the six day tags and lists them in the given order: %s reads %s", (tag, label) => {
		expect(dayTagLabel(tag)).toBe(label);
	});

	it("lists the day tags in the given order and none as an empty string", () => {
		expect(dayTagList(["illness", "travel"])).toBe("Illness, Travel");
		expect(dayTagList([])).toBe("");
	});
});
