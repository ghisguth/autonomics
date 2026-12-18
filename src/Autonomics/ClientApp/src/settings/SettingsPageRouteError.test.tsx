import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { RunRouteRule, SettingsDto } from "../api/types";
import { createQueryClient } from "../api/queries";
import { renderWithProviders } from "../test/renderWithProviders";
import { greenDay, throttleSettings } from "../throttle/testFixtures";
import { routePath } from "./routes";
import { SettingsPage } from "./SettingsPage";

// A number input sanitizes anything unparseable away, so the page-level refusal of a half-typed climb is proven
// with the parse stubbed at the module boundary: the page must show the error and send nothing.
vi.mock("./routes", async (importOriginal) => {
	const actual = await importOriginal<Record<string, unknown>>();
	return { ...actual, toRoutes: () => ({ errors: { [routePath(0, "minElevationGainM")]: "Enter a number" } }) };
});

const river: RunRouteRule = { name: "River bend", namePattern: "(?i)\\briver\\b", minElevationGainM: 0, maxElevationGainM: 50 };
const loaded: SettingsDto = {
	throttle: throttleSettings,
	runClassification: { cadenceLockHrBpm: 162, cadenceLockPaceSPerKm: 390, z2MaxAvgHrBpm: 130, z2MaxZ4Min: 5, rules: [], routes: [river] },
	targets: { weightMinKg: null, weightMaxKg: null, leanMassFloorKg: null, plannedQualityRunsPerWeek: 1, plannedLongRunsPerWeek: 1, plannedStrengthSessionsMin: 2, plannedStrengthSessionsPerWeek: 3 },
	strength: { exercises: [] },
	trainingCalendar: { blocks: [] },
	updatedAt: "2026-12-01T10:00:00Z",
};

describe("SettingsPage route errors", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input, init) => (init?.method === "PUT" ? new Response(init.body as string) : new Response(String(input).endsWith("/hr-zones") ? "[]" : JSON.stringify(loaded))));
	});
	afterEach(() => vi.restoreAllMocks());

	it("refuses a route the parse refused, shows it on the input and sends nothing", async () => {
		const client = createQueryClient(false);
		client.setQueryData(["throttle"], greenDay);
		client.setQueryData(["throttle", "history", "2026-11-10", "2026-12-09"], [greenDay]);
		const user = userEvent.setup();
		renderWithProviders(<SettingsPage />, "/settings", client);
		await screen.findByLabelText("Baseline window (days)");

		await user.click(screen.getByRole("button", { name: "Edit route 1" }));
		await user.type(screen.getByLabelText("Name (route 1)"), "!");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(screen.getByLabelText("Min climb (m) (route 1)")).toHaveAccessibleDescription("Enter a number");
		expect(vi.mocked(fetch).mock.calls.filter((call) => call[1]?.method === "PUT")).toHaveLength(0);
	});
});
