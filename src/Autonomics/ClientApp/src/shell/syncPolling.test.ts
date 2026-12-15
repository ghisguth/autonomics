import { describe, expect, it } from "vitest";
import type { SyncRunDto } from "../api/types";
import { shouldInvalidateSyncResources } from "./syncPolling";

function run(overrides: Partial<SyncRunDto>): SyncRunDto {
	return {
		id: 7,
		trigger: "schedule",
		status: "succeeded",
		startedAt: "2026-12-09T11:59:00Z",
		finishedAt: "2026-12-09T12:00:00Z",
		dailyUpserts: 3,
		activitiesAdded: 1,
		error: null,
		windowFrom: null,
		windowTo: null,
		resumeFrom: null,
		failures: 0,
		failedEndpoints: [],
		failedSteps: [],
		coolDownUntil: null,
		...overrides,
	};
}

describe("shouldInvalidateSyncResources", () => {
	it("never invalidates on the first observation", () => {
		expect(shouldInvalidateSyncResources(undefined, run({ id: 7 }))).toBe(false);
	});

	it("invalidates when the first run appears finished after an empty list was read", () => {
		expect(shouldInvalidateSyncResources(null, run({ id: 1 }))).toBe(true);
	});

	it("does not invalidate for a first run that is still running after an empty list", () => {
		expect(shouldInvalidateSyncResources(null, run({ id: 1, status: "running", finishedAt: null }))).toBe(false);
	});

	it("never invalidates while the newest run is running", () => {
		expect(shouldInvalidateSyncResources(run({ id: 6 }), run({ id: 7, status: "running", finishedAt: null }))).toBe(false);
		expect(shouldInvalidateSyncResources(run({ id: 7, status: "running", finishedAt: null }), run({ id: 7, status: "running", finishedAt: null }))).toBe(false);
	});

	it("invalidates when the run it saw running has finished, with any terminal status", () => {
		const running = run({ id: 7, status: "running", finishedAt: null });
		for (const status of ["succeeded", "partial", "failed", "skipped"] as const) {
			expect(shouldInvalidateSyncResources(running, run({ id: 7, status }))).toBe(true);
		}
	});

	it("invalidates when a newer finished run appeared without ever being seen running", () => {
		expect(shouldInvalidateSyncResources(run({ id: 7 }), run({ id: 8 }))).toBe(true);
	});

	it("does not invalidate when nothing changed", () => {
		expect(shouldInvalidateSyncResources(run({ id: 7 }), run({ id: 7 }))).toBe(false);
		expect(shouldInvalidateSyncResources(run({ id: 7 }), undefined)).toBe(false);
	});
});
