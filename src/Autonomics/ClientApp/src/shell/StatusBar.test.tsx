import { act, screen } from "@testing-library/react";
import { TimeZoneContext } from "../dateRange/timeZone";
import { TEST_TIME_ZONE } from "../test/timeZone";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render as renderPlain } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import type { SyncRunDto } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { StatusBar, StatusBarView } from "./StatusBar";
import { syncRunsRefetchInterval } from "./syncPolling";

const now = new Date("2026-12-09T14:00:00Z");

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
		coolDownUntil: null,
		...overrides,
	};
}

describe("StatusBarView", () => {
	it("shows a succeeded sync with its age and exact instant", () => {
		render(run({}));

		const text = screen.getByText("Synced · 2 h ago");
		expect(text.parentElement).toHaveAttribute("title", "2026-12-09 04:00 PST");
		expect(text.parentElement).toHaveClass("text-good");
	});

	it("shows a failed sync with its error in the tooltip", () => {
		render(run({ status: "failed", error: "Garmin auth expired" }));

		const text = screen.getByText("Sync failed · 2 h ago");
		expect(text.parentElement).toHaveAttribute("title", "2026-12-09 04:00 PST: Garmin auth expired");
		expect(text.parentElement).toHaveClass("text-bad");
	});

	it("shows a partly done sync with its error in the tooltip", () => {
		render(run({ status: "partial", error: "2 failures; first: Transport at sleep 2026-12-08" }));

		const text = screen.getByText("Sync partly done · 2 h ago");
		expect(text.parentElement).toHaveAttribute("title", "2026-12-09 04:00 PST: 2 failures; first: Transport at sleep 2026-12-08");
		expect(text.parentElement).toHaveClass("text-caution");
	});

	it("shows a running sync from its start", () => {
		render(run({ status: "running", finishedAt: null, startedAt: "2026-12-09T13:55:00Z" }));

		const text = screen.getByText("Sync running, started · 5 min ago");
		expect(text.parentElement).toHaveAttribute("title", "2026-12-09 05:55 PST");
		expect(text.parentElement).toHaveClass("text-brand");
	});

	it("shows a skipped sync", () => {
		render(run({ status: "skipped" }));

		expect(screen.getByText("Sync skipped · 2 h ago").parentElement).toHaveClass("text-caution");
	});

	it("says a stub sync did not contact Garmin", () => {
		render(run({ status: "stub" }));

		const text = screen.getByText("Sync stub, Garmin not contacted · 2 h ago");
		expect(text.parentElement).toHaveClass("text-muted");
		expect(text.parentElement).toHaveAttribute("title", "2026-12-09 04:00 PST");
	});

	it("shows a narrow age below sm and keeps the full text for a screen reader and from sm up", () => {
		render(run({ finishedAt: "2026-12-09T09:00:00Z" }));

		const short = screen.getByText("5h");
		expect(short).toHaveAttribute("aria-hidden", "true");
		expect(short).toHaveClass("sm:hidden");
		const full = screen.getByText("Synced · 5 h ago");
		expect(full).toHaveClass("sr-only", "sm:not-sr-only");
		expect(full.parentElement).toHaveAttribute("title", "2026-12-09 01:00 PST");
	});

	it("shows only the icon below sm when there is no age", () => {
		render(null);

		expect(screen.getByText("No sync yet")).toHaveClass("sr-only", "sm:not-sr-only");
		expect(screen.getByText("No sync yet").parentElement?.querySelectorAll("span[aria-hidden]")).toHaveLength(0);
	});

	it("says when there was no sync yet", () => {
		render(null);

		expect(screen.getByText("No sync yet")).toBeInTheDocument();
		expect(screen.queryByText(/ago/)).not.toBeInTheDocument();
	});

	it("says when the status is unavailable and why", () => {
		renderWithProviders(<StatusBarView latestRun={null} error={new Error("No database is configured.")} now={now} timeZone={TEST_TIME_ZONE} />);

		const text = screen.getByText("Sync status unavailable");
		expect(text.parentElement).toHaveAttribute("title", "No database is configured.");
		expect(screen.queryByText("No sync yet")).not.toBeInTheDocument();
	});

	function render(latestRun: SyncRunDto | null) {
		renderWithProviders(<StatusBarView latestRun={latestRun} error={null} now={now} timeZone={TEST_TIME_ZONE} />);
	}
});

describe("StatusBar", () => {
	afterEach(() => vi.restoreAllMocks());

	it("reads the newest sync run from the base path", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify([run({ status: "stub" })])));

		renderWithProviders(<StatusBar />);

		expect(await screen.findByText(/Sync stub, Garmin not contacted/)).toBeInTheDocument();
		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/sync/runs?limit=1");
	});

	it("shows No sync yet for an empty list", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("[]"));

		renderWithProviders(<StatusBar />);

		expect(await screen.findByText("No sync yet")).toBeInTheDocument();
	});

	it("shows the problem title when the API has no database", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }));

		renderWithProviders(<StatusBar />);

		const text = await screen.findByText("Sync status unavailable");
		expect(text.parentElement).toHaveAttribute("title", "No database is configured.");
	});
});

describe("StatusBar age", () => {
	afterEach(() => {
		vi.useRealTimers();
		vi.restoreAllMocks();
	});

	it("moves the age on while the query data is unchanged, and stops ticking on unmount", async () => {
		vi.useFakeTimers({ toFake: ["setInterval", "clearInterval", "Date"], now: new Date("2026-12-09T12:05:00Z") });
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify([run({ finishedAt: "2026-12-09T12:00:00Z" })])));

		const view = renderWithProviders(<StatusBar />);
		expect(await screen.findByText("Synced · 5 min ago")).toBeInTheDocument();

		await act(async () => {
			vi.advanceTimersByTime(60_000);
		});
		expect(screen.getByText("Synced · 6 min ago")).toBeInTheDocument();

		view.unmount();
		expect(vi.getTimerCount()).toBe(0);
	});
});

describe("syncRunsRefetchInterval", () => {
	it("polls every 5 s while the newest run is running, else every minute", () => {
		expect(syncRunsRefetchInterval(run({ status: "running", finishedAt: null }))).toBe(5000);
		expect(syncRunsRefetchInterval(run({ status: "succeeded" }))).toBe(60_000);
		expect(syncRunsRefetchInterval(run({ status: "failed" }))).toBe(60_000);
		expect(syncRunsRefetchInterval(undefined)).toBe(60_000);
	});
});

describe("StatusBar refreshing", () => {
	afterEach(() => vi.restoreAllMocks());

	function mountWithClient(client: QueryClient) {
		renderPlain(
			<TimeZoneContext.Provider value={TEST_TIME_ZONE}>
				<QueryClientProvider client={client}>
					<StatusBar />
				</QueryClientProvider>
			</TimeZoneContext.Provider>,
		);
	}

	it("refreshes every synced resource when a run finishes between two reads", async () => {
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		const answers = [[run({ id: 7 })], [run({ id: 8, startedAt: "2026-12-09T13:00:00Z", finishedAt: "2026-12-09T13:00:01Z" })]];
		let fetchCount = 0;
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify(answers[Math.min(fetchCount++, 1)])));

		mountWithClient(client);
		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
		await client.refetchQueries({ queryKey: ["sync-runs"] });

		await vi.waitFor(() => expect(invalidate.mock.calls.map((call) => (call[0]?.queryKey as string[])[0])).toEqual(["throttle", "summary", "weekly", "runs", "strength", "wellness", "sync-runs", "garmin-auth"]));
	});

	it("does not refresh anything on the first load", async () => {
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify([run({ id: 7 })])));

		mountWithClient(client);

		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
	});

	it("refreshes once when the first run appears already finished after an empty list", async () => {
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		let fetchCount = 0;
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify(fetchCount++ === 0 ? [] : [run({ id: 1 })])));

		mountWithClient(client);
		expect(await screen.findByText("No sync yet")).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
		await client.refetchQueries({ queryKey: ["sync-runs"] });

		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		await vi.waitFor(() => expect(invalidate).toHaveBeenCalledTimes(8));
	});

	it("does not count a failed read as an empty list", async () => {
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		let fetchCount = 0;
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => (fetchCount++ === 0 ? new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }) : new Response(JSON.stringify([run({ id: 1 })]))));

		mountWithClient(client);
		expect(await screen.findByText("Sync status unavailable")).toBeInTheDocument();
		await client.refetchQueries({ queryKey: ["sync-runs"] });

		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
	});
});
