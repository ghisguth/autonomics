import type { HrZoneProfileDto } from "../../src/api/types";

/** `GET /api/settings/hr-zones`: two invented profiles, newest first. */
export const hrZoneProfiles: HrZoneProfileDto[] = [
	{ id: 2, validFrom: "2026-06-01", method: "hrr", maxHrBpm: 186, restingHrBpm: 48, z1Floor: 110, z2Floor: 128, z3Floor: 146, z4Floor: 160, z5Floor: 174, note: "Re-tested after the spring block." },
	{ id: 1, validFrom: "2025-03-01", method: "percentMax", maxHrBpm: 188, restingHrBpm: 51, z1Floor: 94, z2Floor: 113, z3Floor: 132, z4Floor: 150, z5Floor: 169, note: null },
];
