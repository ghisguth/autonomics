import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import App from "./App";
import { createQueryClient } from "./api/queries";
import type { StatusResponse } from "./api/types";
import { bodyGoal, readings } from "./body/testFixtures";
import { hypotheses } from "./hypotheses/testFixtures";
import { comparisons } from "./runs/testFixtures";
import { strength } from "./strength/testFixtures";
import { summary, weeks } from "./summary/testFixtures";
import { wellnessResponse } from "./wellness/testFixtures";
import { greenDay } from "./throttle/testFixtures";

const status: StatusResponse = {
	application: "Autonomics",
	version: "1.0.0+test",
	commit: null,
	environment: "Development",
	serverTimeUtc: "2026-12-08T12:00:00Z",
	database: "reachable",
	blobDatabase: "notConfigured",
	timeZone: "America/Los_Angeles",
	today: "2026-12-08",
	nextScheduledSyncAt: "2026-11-18T23:00:00.000Z",
};

function renderAt(url: string) {
	history.pushState(null, "", url);
	return render(<App client={createQueryClient(false)} />);
}

describe("App", () => {
	// Preload all seven lazy route chunks so cold transforms do not eat into findBy* waits under parallel load.
	beforeAll(async () => {
		await Promise.all([
			import("./settings/SettingsPage"),
			import("./summary/SummaryPage"),
			import("./runs/RunsPage"),
			import("./strength/StrengthPage"),
			import("./wellness/WellnessPage"),
			import("./body/BodyPage"),
			import("./hypotheses/HypothesesPage"),
		]);
	});
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const url = String(input);
			const path = url.split("?")[0];
			const bodies: Record<string, unknown> = {
				"/autonomics/api/status": status,
				"/autonomics/api/auth/garmin/status": { status: "connected", updatedAt: "2026-12-08T11:00:00Z", lastError: null },
				"/autonomics/api/throttle": greenDay,
				"/autonomics/api/summary": summary,
				"/autonomics/api/weekly": { from: summary.from, to: summary.to, weeks, digestWeekStart: null, digest: [], review: null },
				"/autonomics/api/runs/comparisons": comparisons,
				"/autonomics/api/strength": strength,
				"/autonomics/api/wellness": wellnessResponse([]),
				"/autonomics/api/body": readings,
				"/autonomics/api/body/goal": bodyGoal,
				"/autonomics/api/hypotheses": hypotheses,
			};
			return new Response(JSON.stringify(bodies[path] ?? []));
		});
	});
	afterEach(() => {
		vi.useRealTimers();
		vi.restoreAllMocks();
	});

	it("asks for the default range ending on the day in the configured zone", async () => {
		// Allow headroom past React 19's 300ms Suspense fallback throttle under parallel load.
		vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-09T23:30:00Z") });
		const answer = vi.mocked(fetch).getMockImplementation()!;
		vi.mocked(fetch).mockImplementation(async (input, init) => (String(input) === "/autonomics/api/status" ? new Response(JSON.stringify({ ...status, timeZone: "Europe/Berlin" })) : answer(input, init)));

		renderAt("/autonomics/summary");

		await screen.findByRole("group", { name: "Avg HRV" }, { timeout: 3000 });
		const urls = vi.mocked(fetch).mock.calls.map((call) => String(call[0]));
		expect(urls.some((url) => url.startsWith("/autonomics/api/summary?from=2026-09-12&to=2026-12-10"))).toBe(true);
	});

	it("shows the System status card on Settings, fetched from the base path", async () => {
		const answer = vi.mocked(fetch).getMockImplementation()!;
		vi.mocked(fetch).mockImplementation(async (input, init) => (String(input) === "/autonomics/api/settings" ? new Response("{}", { status: 503 }) : answer(input, init)));
		renderAt("/autonomics/settings");

		const card = await screen.findByRole("region", { name: "System status" }, { timeout: 3000 });
		expect(await within(card).findByText("1.0.0+test")).toBeInTheDocument();
		expect(within(card).getByText("reachable")).toBeInTheDocument();
		expect(within(card).getByText("not configured")).toBeInTheDocument();
		expect(fetch).toHaveBeenCalledWith("/autonomics/api/status", expect.anything());
	});

	it("shows no service info on the dashboard and no footer", async () => {
		renderAt("/autonomics/");

		await screen.findByText("No sync yet");
		expect(screen.queryByRole("region", { name: "System status" })).not.toBeInTheDocument();
		expect(screen.queryByRole("contentinfo")).not.toBeInTheDocument();
	});

	it.each([
		["/autonomics/", "Dashboard"],
		["/autonomics/summary", "Summary"],
		["/autonomics/runs", "Runs"],
		["/autonomics/strength", "Strength"],
		["/autonomics/wellness", "Wellness"],
		["/autonomics/body", "Body"],
		["/autonomics/hypotheses", "Hypotheses"],
		["/autonomics/settings", "Settings"],
	])("keeps the %s page title for screen readers only (%s)", async (url, title) => {
		renderAt(url);

		const heading = await screen.findByRole("heading", { level: 1, name: title }, { timeout: 3000 });
		expect(heading).toHaveAttribute("class", "sr-only");
	});

	// passes-at-base: at Base there is no boundary and the content simply renders; this guards that the boundary resolves and leaves no fallback behind
	it("resolves the route boundary until the fallback is gone", async () => {
		renderAt("/autonomics/body");

		expect(await screen.findByRole("table", { name: "Daily body measurements" }, { timeout: 3000 })).toBeInTheDocument();
		expect(screen.queryByText("Loading…")).not.toBeInTheDocument();
	});

	it("shows the sync status and the shell controls in the header", async () => {
		renderAt("/autonomics/");

		expect(await screen.findByText("No sync yet")).toBeInTheDocument();
		expect(fetch).toHaveBeenCalledWith("/autonomics/api/sync/runs?limit=1", expect.anything());
		expect(screen.getByRole("button", { name: "Upload FitIndex CSV" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Export as Markdown" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Switch to dark theme" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Sync now" })).toBeInTheDocument();
		expect(fetch).toHaveBeenCalledWith("/autonomics/api/auth/garmin/status", expect.anything());
		expect(screen.queryByRole("region", { name: "Garmin connection" })).not.toBeInTheDocument();
	});

	it("shows the re-auth banner under the header when the Garmin session expired", async () => {
		const answer = vi.mocked(fetch).getMockImplementation()!;
		vi.mocked(fetch).mockImplementation(async (input, init) =>
			String(input) === "/autonomics/api/auth/garmin/status" ? new Response(JSON.stringify({ status: "expired", updatedAt: "2026-12-10T07:00:00Z", lastError: null })) : answer(input, init),
		);

		renderAt("/autonomics/");

		const banner = await screen.findByRole("region", { name: "Garmin connection" });
		expect(within(banner).getByText("Garmin session expired. Log in to resume syncing.")).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Sync now" })).toBeDisabled();
	});

	it("says when the API is unreachable, on Settings", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("", { status: 503 }));

		renderAt("/autonomics/settings");

		expect(await screen.findByText(/API unreachable/, {}, { timeout: 3000 })).toBeInTheDocument();
	});

	it("renders the wellness families on /wellness with the VO2 keys requested", async () => {
		renderAt("/autonomics/wellness?range=30d");

		expect(await screen.findByRole("heading", { level: 1, name: "Wellness" }, { timeout: 3000 })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Wellness" })).toHaveAttribute("aria-current", "page");
		expect(screen.queryByText("Not built yet")).not.toBeInTheDocument();
		expect(await screen.findByRole("button", { name: "VO2 and ACWR" })).toHaveAttribute("aria-pressed", "true");
		expect(await screen.findByRole("heading", { level: 3, name: "VO2 max" })).toBeInTheDocument();
		const call = vi
			.mocked(fetch)
			.mock.calls.map((c) => String(c[0]))
			.find((url) => url.startsWith("/autonomics/api/wellness?from="));
		expect(call).toContain("metrics=vo2Max");
	});

	it("renders the body readings on /body with the range query", async () => {
		renderAt("/autonomics/body?range=30d");

		expect(await screen.findByRole("heading", { level: 1, name: "Body" }, { timeout: 3000 })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Body" })).toHaveAttribute("aria-current", "page");
		expect(await screen.findByRole("button", { name: "Scale" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("table", { name: "Daily body measurements" })).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.some((call) => String(call[0]).startsWith("/autonomics/api/body?from="))).toBe(true);
	});

	it("renders the run comparisons on /runs with the range queries", async () => {
		renderAt("/autonomics/runs?range=30d");

		expect(await screen.findByRole("heading", { level: 1, name: "Runs" }, { timeout: 3000 })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Runs" })).toHaveAttribute("aria-current", "page");
		expect(screen.queryByText("Not built yet")).not.toBeInTheDocument();
		expect(await screen.findByRole("heading", { level: 2, name: /Threshold/ })).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.some((call) => String(call[0]).startsWith("/autonomics/api/runs/comparisons?from="))).toBe(true);
	});

	it("renders the strength progression on /strength with the range queries", async () => {
		renderAt("/autonomics/strength?range=30d");

		expect(await screen.findByRole("heading", { level: 1, name: "Strength" }, { timeout: 3000 })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Strength" })).toHaveAttribute("aria-current", "page");
		expect(screen.queryByText("Not built yet")).not.toBeInTheDocument();
		expect(await screen.findByRole("heading", { level: 2, name: /Full Body A/ })).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.some((call) => String(call[0]).startsWith("/autonomics/api/strength?from="))).toBe(true);
	});

	it("renders the summary page on /summary with its range queries", async () => {
		renderAt("/autonomics/summary?range=30d");

		expect(await screen.findByRole("heading", { level: 1, name: "Summary" }, { timeout: 3000 })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Summary" })).toHaveAttribute("aria-current", "page");
		expect(screen.queryByText("Not built yet")).not.toBeInTheDocument();
		expect(await screen.findByRole("group", { name: "Avg HRV" })).toBeInTheDocument();
	});

	it("renders the dashboard with the Readiness Throttle first", async () => {
		renderAt("/autonomics/");

		expect(await screen.findByRole("heading", { level: 1, name: "Dashboard" })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Dashboard" })).toHaveAttribute("aria-current", "page");
		expect(await screen.findByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
		expect(screen.queryByText("Not built yet")).not.toBeInTheDocument();
	});

	it("marks only the current nav link", async () => {
		renderAt("/autonomics/runs");

		expect(await screen.findByRole("link", { name: "Runs" })).toHaveAttribute("aria-current", "page");
		expect(screen.getByRole("link", { name: "Dashboard" })).not.toHaveAttribute("aria-current");
	});

	it("renders Page not found with a link back to the dashboard", async () => {
		renderAt("/autonomics/nowhere");

		expect(await screen.findByRole("heading", { name: "Page not found" })).toBeInTheDocument();
		await userEvent.click(screen.getByRole("link", { name: "Go to Dashboard" }));
		expect(screen.getByRole("heading", { level: 1, name: "Dashboard" })).toBeInTheDocument();
		expect(window.location.pathname).toBe("/autonomics");
	});

	it("shows the range from the URL and keeps it on nav links", async () => {
		renderAt("/autonomics/runs?range=30d&tab=a");

		expect(await screen.findByRole("heading", { level: 1, name: "Runs" }, { timeout: 3000 })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Runs" })).toHaveAttribute("aria-current", "page");
		expect(screen.getByRole("combobox", { name: "Date range" })).toHaveDisplayValue("Last 30 days");

		await userEvent.click(screen.getByRole("link", { name: "Summary" }));

		expect(window.location.pathname).toBe("/autonomics/summary");
		expect(window.location.search).toBe("?range=30d");
	});

	it("renders the settings form on /settings", async () => {
		renderAt("/autonomics/settings");

		expect(await screen.findByRole("heading", { level: 1, name: "Settings" }, { timeout: 3000 })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Settings" })).toHaveAttribute("aria-current", "page");
		expect(screen.queryByText("Not built yet")).not.toBeInTheDocument();
	});

	it("hides the range control on Settings", async () => {
		renderAt("/autonomics/settings");

		await screen.findByRole("heading", { level: 1, name: "Settings" }, { timeout: 3000 });
		expect(screen.queryByRole("combobox", { name: "Date range" })).not.toBeInTheDocument();
	});

	it("shows the range control on the dashboard", async () => {
		renderAt("/autonomics/");

		expect(await screen.findByRole("combobox", { name: "Date range" })).toHaveDisplayValue("Last 90 days");
	});
});
