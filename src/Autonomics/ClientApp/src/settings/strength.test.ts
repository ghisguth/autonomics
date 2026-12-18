import { describe, expect, it } from "vitest";
import type { StrengthSettings } from "../api/types";
import { blankStrength, matchStrengthPath, strengthInputId, strengthPath, strengthPristine, toStrengthDrafts, toStrengthExercises } from "./strength";

const loaded: StrengthSettings = {
	exercises: [
		{ exercise: "Leg Press", minReps: 8, maxReps: 12, incrementKg: 2.5 },
		{ exercise: "Pull Up", minReps: 6, maxReps: 10, incrementKg: null },
	],
};

describe("strength", () => {
	it("maps the loaded exercises to text drafts, an empty increment as an empty input", () => {
		const drafts = toStrengthDrafts(loaded.exercises);
		expect(drafts).toEqual([
			{ exercise: "Leg Press", minReps: "8", maxReps: "12", incrementKg: "2.5" },
			{ exercise: "Pull Up", minReps: "6", maxReps: "10", incrementKg: "" },
		]);
		expect(strengthPristine(drafts, loaded.exercises)).toBe(true);
		expect(strengthPristine([{ ...drafts[0], minReps: "9" }, drafts[1]], loaded.exercises)).toBe(false);
	});

	it("parses the drafts back, trimming the name and clearing an empty increment", () => {
		const parsed = toStrengthExercises([
			{ exercise: "  Leg Press  ", minReps: "8", maxReps: "12", incrementKg: " 2.5 " },
			{ exercise: "Pull Up", minReps: "6", maxReps: "10", incrementKg: "" },
		]);

		expect(parsed).toEqual({
			exercises: [
				{ exercise: "Leg Press", minReps: 8, maxReps: 12, incrementKg: 2.5 },
				{ exercise: "Pull Up", minReps: 6, maxReps: 10, incrementKg: null },
			],
		});
	});

	it("refuses a blank name, a fractional rep count and a non-number increment on their own field", () => {
		const parsed = toStrengthExercises([
			{ exercise: "  ", minReps: "8.5", maxReps: "", incrementKg: "heavy" },
			{ ...blankStrength(), exercise: "Squat", minReps: "8", maxReps: "12" },
		]);

		expect("errors" in parsed ? parsed.errors : {}).toEqual({
			[strengthPath(0, "exercise")]: "Required",
			[strengthPath(0, "minReps")]: "Enter a whole number",
			[strengthPath(0, "maxReps")]: "Required",
			[strengthPath(0, "incrementKg")]: "Enter a number",
		});
	});

	it("keys the input ids and the server error paths per row and field", () => {
		expect(strengthInputId(1, "minReps")).toBe("strength-1-minReps");
		expect(strengthPath(1, "incrementKg")).toBe("strength.exercises[1].incrementKg");
		expect(matchStrengthPath("strength.exercises[1].incrementKg", 2)).toBe("strength.exercises[1].incrementKg");
		expect(matchStrengthPath("strength.exercises[0].exercise", 1)).toBe("strength.exercises[0].exercise");
		expect(matchStrengthPath("strength.exercises[2].exercise", 2)).toBeNull();
		expect(matchStrengthPath("strength.exercises[0].bogus", 2)).toBeNull();
		expect(matchStrengthPath("throttle.baselineDays", 2)).toBeNull();
	});
});
