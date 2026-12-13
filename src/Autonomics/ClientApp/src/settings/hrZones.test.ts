import { describe, expect, it } from "vitest";
import type { HrZoneProfileDto } from "../api/types";
import { toNewProfile, toValues } from "./hrZones";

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
