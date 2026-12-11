import { describe, expect, it } from "vitest";
import type { HrZoneProfileDto } from "../api/types";
import { affectedRange, describeRange, toNewProfile, toValues } from "./hrZones";

const dates = (...validFrom: string[]) => validFrom.map((date) => ({ validFrom: date }));

describe("affectedRange", () => {
	it("ends the day before the next profile when inserted before the oldest", () => {
		expect(affectedRange(dates("2026-06-01", "2026-01-01"), "2025-03-10")).toEqual({ from: "2025-03-10", to: "2025-12-31" });
	});

	it("ends the day before the next profile when between two, the saved date included or not", () => {
		expect(affectedRange(dates("2026-06-01", "2026-01-01"), "2026-03-01")).toEqual({ from: "2026-03-01", to: "2026-05-31" });
		expect(affectedRange(dates("2026-06-01", "2026-03-01", "2026-01-01"), "2026-03-01")).toEqual({ from: "2026-03-01", to: "2026-05-31" });
	});

	it("is open-ended after the newest, and for an empty history", () => {
		expect(affectedRange(dates("2026-06-01", "2026-01-01"), "2026-06-01")).toEqual({ from: "2026-06-01", to: null });
		expect(affectedRange(dates("2026-06-01"), "2026-12-01")).toEqual({ from: "2026-12-01", to: null });
		expect(affectedRange([], "2026-12-01")).toEqual({ from: "2026-12-01", to: null });
	});

	it("crosses month and year boundaries and a leap day", () => {
		expect(affectedRange(dates("2026-03-01"), "2026-01-15").to).toBe("2026-02-28");
		expect(affectedRange(dates("2024-03-01"), "2024-01-15").to).toBe("2024-02-29");
		expect(affectedRange(dates("2027-01-01"), "2026-06-01").to).toBe("2026-12-31");
	});
});

describe("describeRange", () => {
	it("names a closed and an open range", () => {
		expect(describeRange({ from: "2026-06-01", to: "2026-08-31" })).toBe("from 2026-06-01 to 2026-08-31");
		expect(describeRange({ from: "2026-06-01", to: null })).toBe("from 2026-06-01 onward");
	});
});

describe("toValues", () => {
	const profile: HrZoneProfileDto = { id: 2, validFrom: "2026-06-01", method: "garmin", maxHrBpm: 190, restingHrBpm: 50, z1Floor: 100, z2Floor: 120, z3Floor: 140, z4Floor: 160, z5Floor: 175, note: "Lab test" };

	it("turns a stored profile into form text and back", () => {
		const values = toValues(profile);

		expect(values).toMatchObject({ validFrom: "2026-06-01", method: "garmin", maxHrBpm: "190", z5Floor: "175", note: "Lab test" });
		const { id, ...body } = profile;
		expect(id).toBe(2);
		expect(toNewProfile(values)).toEqual({ profile: body });
	});

	it("shows a null note as empty text", () => {
		expect(toValues({ ...profile, note: null }).note).toBe("");
		expect(toValues({ ...profile, note: null })).toEqual({ ...toValues(profile), note: "" });
	});
});
