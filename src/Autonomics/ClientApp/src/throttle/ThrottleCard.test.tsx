import { screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { SettingsDto } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { ThrottleCard } from "./ThrottleCard";
import { greenDay, throttleSettings } from "./testFixtures";

const settings = {
	throttle: throttleSettings,
	runClassification: { cadenceLockHrBpm: 162, cadenceLockPaceSPerKm: 390, z2MaxAvgHrBpm: 130, z2MaxZ4Min: 5, rules: [], routes: [] },
	targets: { weightMinKg: null, weightMaxKg: null, leanMassFloorKg: null, plannedQualityRunsPerWeek: 1, plannedLongRunsPerWeek: 1, plannedStrengthSessionsMin: 2, plannedStrengthSessionsPerWeek: 3 },
	strength: { exercises: [] },
	trainingCalendar: { blocks: [] },
	updatedAt: null,
} satisfies SettingsDto;

describe("ThrottleCard", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const url = String(input);
			if (url === "/autonomics/api/throttle") {
				return new Response(JSON.stringify(greenDay));
			}

			return url === "/autonomics/api/settings" ? new Response(JSON.stringify(settings)) : new Response("", { status: 404 });
		});
	});
	afterEach(() => vi.restoreAllMocks());

	it("reads today's throttle and the settings, then shows the card with the window labels", async () => {
		renderWithProviders(<ThrottleCard />);

		expect(screen.getByText(/Loading the Readiness Throttle/)).toBeInTheDocument();
		expect(await screen.findByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
		expect(screen.getByRole("group", { name: "Sleep" })).toHaveAttribute("title", expect.stringContaining("3-day average vs 60-day baseline"));
		expect(screen.getByRole("group", { name: "Readiness" })).toHaveAttribute("title", expect.stringContaining("3-day average vs 60-day baseline"));
		expect(
			vi
				.mocked(fetch)
				.mock.calls.map((call) => String(call[0]))
				.sort(),
		).toEqual(["/autonomics/api/settings", "/autonomics/api/throttle"]);
	});

	it("says why the throttle is unavailable", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured.", status: 503 }), { status: 503 }));

		renderWithProviders(<ThrottleCard />);

		expect(await screen.findByText("Throttle unavailable: No database is configured.")).toBeInTheDocument();
	});
});
