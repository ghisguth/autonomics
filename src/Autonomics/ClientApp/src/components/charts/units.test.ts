import { describe, expect, it } from "vitest";
import { decimalsOf } from "./units";

describe("decimalsOf", () => {
	it.each([
		["score", 0],
		["points", 0],
		["mmHg", 0],
		["min", 0],
		["kcal", 0],
		["ml", 0],
		["ms", 0],
		["bpm", 0],
		["steps", 0],
		["load", 0],
		["km", 1],
		["cm", 1],
		["h", 1],
		["brpm", 1],
		["ml/kg/min", 1],
		["kg", 1],
		["%", 1],
		["ratio", 2],
		["widgets", 1],
	])("gives %s %i decimals", (unit, digits) => {
		expect(decimalsOf(unit)).toBe(digits);
	});
});
