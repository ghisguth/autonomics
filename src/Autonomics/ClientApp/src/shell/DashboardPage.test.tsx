import { screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { comparisons } from "../runs/testFixtures";
import { strength } from "../strength/testFixtures";
import { greenDay, redDay } from "../throttle/testFixtures";
import { renderWithProviders } from "../test/renderWithProviders";
import { wellnessResponse } from "../wellness/testFixtures";
import { DashboardPage } from "./DashboardPage";

describe("DashboardPage", () => {
	beforeEach(() => {
		vi.useFakeTimers({ toFake: ["Date"] });
		vi.setSystemTime(new Date("2026-12-09T20:00:00Z"));
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const bodies: Record<string, unknown> = {
				"/autonomics/api/throttle": greenDay,
				"/autonomics/api/throttle/history": [greenDay, redDay],
				"/autonomics/api/wellness": wellnessResponse([]),
				"/autonomics/api/runs/comparisons": comparisons,
				"/autonomics/api/strength": strength,
			};
			return new Response(JSON.stringify(bodies[String(input).split("?")[0]] ?? []));
		});
	});
	afterEach(() => {
		vi.restoreAllMocks();
		vi.useRealTimers();
	});

	it("puts the training snapshot after the throttle history, never above the verdict", async () => {
		renderWithProviders(<DashboardPage />);

		const verdict = await screen.findByRole("heading", { name: "Condition Green" });
		const history = await screen.findByText("2 days: 1 Green, 1 Red, 0 Unknown");
		const snapshot = await screen.findByRole("heading", { level: 2, name: "Training snapshot" });

		expect(verdict.compareDocumentPosition(history) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
		expect(history.compareDocumentPosition(snapshot) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
	});
});
