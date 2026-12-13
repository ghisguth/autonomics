import { act, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { comparisons } from "../runs/testFixtures";
import { strength } from "../strength/testFixtures";
import { summary } from "../summary/testFixtures";
import { greenDay, redDay, unknownDay } from "../throttle/testFixtures";
import { renderWithProviders } from "../test/renderWithProviders";
import { wellnessResponse } from "../wellness/testFixtures";
import { DashboardPage } from "./DashboardPage";

/** The getting-started check the card makes: the API maximum of 3660 days ending on the frozen today. */
const lookback = "/autonomics/api/summary?from=2016-12-02&to=2026-12-09";

/** The same check after the open tab rolls over at midnight: the 3660-day window ends on the new today. */
const rolledOver = "/autonomics/api/summary?from=2016-12-03&to=2026-12-10";

describe("DashboardPage", () => {
	let wellnessDays = 12;
	let throttle = greenDay;
	let authStatus = "expired";

	beforeEach(() => {
		wellnessDays = 12;
		throttle = greenDay;
		authStatus = "expired";
		vi.useFakeTimers({ toFake: ["Date"] });
		vi.setSystemTime(new Date("2026-12-09T20:00:00Z"));
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const bodies: Record<string, unknown> = {
				"/autonomics/api/throttle": throttle,
				"/autonomics/api/throttle/history": [greenDay, redDay],
				"/autonomics/api/summary": { ...summary, daysWithData: wellnessDays },
				"/autonomics/api/auth/garmin/status": { status: authStatus, updatedAt: null, lastError: null },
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

	it("shows Getting started under the verdict when no wellness day exists", async () => {
		wellnessDays = 0;
		throttle = unknownDay;

		renderWithProviders(<DashboardPage />);

		const verdict = await screen.findByRole("heading", { name: "Condition Unknown" });
		const card = await screen.findByRole("heading", { name: "Getting started" });
		const strip = await screen.findByText("2 days: 1 Green, 1 Red, 0 Unknown");
		expect(verdict.compareDocumentPosition(card) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
		expect(card.compareDocumentPosition(strip) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
		expect(screen.getByText("Connect Garmin from the banner above.")).toBeInTheDocument();
		expect(fetch).toHaveBeenCalledWith(lookback, expect.anything());
	});

	it("shows the no-e-mail step-one wording when the Garmin status is notConfigured", async () => {
		authStatus = "notConfigured";
		wellnessDays = 0;

		renderWithProviders(<DashboardPage />);

		await screen.findByRole("heading", { name: "Getting started" });
		expect(screen.getByText("Set your Garmin e-mail (see the README), then connect from the banner above.")).toBeInTheDocument();
		expect(screen.queryByText("Connect Garmin from the banner above.")).toBeNull();
	});

	it("rolls the getting-started summary window over at midnight in an open tab", async () => {
		wellnessDays = 0;

		renderWithProviders(<DashboardPage />);
		await screen.findByRole("heading", { name: "Getting started" });
		await waitFor(() => expect(fetch).toHaveBeenCalledWith(lookback, expect.anything()));

		vi.setSystemTime(new Date("2026-12-10T08:30:00Z"));
		act(() => {
			document.dispatchEvent(new Event("visibilitychange"));
		});

		await vi.waitFor(() => expect(fetch).toHaveBeenCalledWith(rolledOver, expect.anything()));
	});

	it("keeps Getting started away when only the dashboard range is empty", async () => {
		renderWithProviders(<DashboardPage />);

		await waitFor(() => expect(fetch).toHaveBeenCalledWith(lookback, expect.anything()));
		await screen.findByRole("heading", { level: 2, name: "Training snapshot" });

		expect(screen.queryByRole("heading", { name: "Getting started" })).toBeNull();
	});
});
