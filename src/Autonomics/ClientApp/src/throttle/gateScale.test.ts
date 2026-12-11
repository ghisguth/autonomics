import { describe, expect, it } from "vitest";
import { gateScale } from "./gateScale";

describe("gateScale", () => {
	it("keeps every mark inside the domain, off the edges", () => {
		const scale = gateScale(52.3, [44.6, 50.1]);

		expect(scale).not.toBeNull();
		for (const position of [scale!.value, ...scale!.marks]) {
			expect(position).toBeGreaterThan(0);
			expect(position).toBeLessThan(100);
		}
	});

	it("keeps the order of the numbers", () => {
		const scale = gateScale(40, [44.6, 50.1]);

		expect(scale!.value).toBeLessThan(scale!.marks[0]!);
		expect(scale!.marks[0]).toBeLessThan(scale!.marks[1]!);
	});

	it("puts a value equal to the floor on the floor's mark, inside the domain", () => {
		const scale = gateScale(70, [70, 78]);

		expect(scale!.value).toBe(scale!.marks[0]);
		expect(scale!.value).toBeGreaterThan(0);
		expect(scale!.marks[1]).toBeLessThan(100);
	});

	it("works when every number is the same", () => {
		const scale = gateScale(5, [5]);

		expect(scale!.value).toBe(50);
		expect(scale!.marks).toEqual([50]);
	});

	it("leaves a missing mark null and drops the whole bar for a missing value", () => {
		expect(gateScale(60, [null, 50])!.marks[0]).toBeNull();
		expect(gateScale(null, [50, 40])).toBeNull();
	});
});
