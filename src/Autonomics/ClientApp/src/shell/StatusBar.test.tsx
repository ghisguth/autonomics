import { act, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { TimeZoneContext } from "../dateRange/timeZone";
import { TEST_TIME_ZONE } from "../test/timeZone";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render as renderPlain } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import type { StatusResponse, SyncRunDto } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { StatusBar, StatusBarView } from "./StatusBar";
import { syncRunsRefetchInterval } from "./syncPolling";

const now = new Date("2026-12-09T14:00:00Z");
const statusUrl = "/autonomics/api/status";

const status: StatusResponse = {
	application: "Autonomics",
	version: "1.0.0",
	commit: null,
	environment: "Production",
	serverTimeUtc: "2026-12-09T14:00:00Z",
	database: "reachable",
	blobDatabase: "reachable",
	timeZone: "America/Los_Angeles",
	today: "2026-12-09",
	nextScheduledSyncAt: "2026-12-09T17:00:00Z",
};

/** Answers `/api/status` with a status and every other URL with `runs(n)`, `n` counting the sync-run reads only. */
function routeFetch(runs: (n: number) => Response) {
	let runReads = 0;
	return vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => (String(input) === statusUrl ? new Response(JSON.stringify(status)) : runs(runReads++)));
}

const runCalls = (fetchMock: { mock: { calls: unknown[][] } }) => fetchMock.mock.calls.filter((call) => String(call[0]).includes("/sync/runs"));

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
		renderWithProviders(<StatusBarView latestRun={null} error={new Error("No database is configured.")} now={now} timeZone={TEST_TIME_ZONE} nextScheduledSyncAt={nextScheduledSyncAt} />);

		const text = screen.getByText("Sync status unavailable");
		expect(text.parentElement).toHaveAttribute("title", "No database is configured.");
		expect(screen.queryByText("No sync yet")).not.toBeInTheDocument();
	});

	it("keeps showing a cached run when a refetch fails", () => {
		renderWithProviders(<StatusBarView latestRun={run({})} error={new Error("Failed to fetch")} now={now} timeZone={TEST_TIME_ZONE} nextScheduledSyncAt={nextScheduledSyncAt} />);

		expect(screen.getByText("Synced · 2 h ago")).toBeInTheDocument();
		expect(screen.queryByText("Sync status unavailable")).not.toBeInTheDocument();
	});

	const nextScheduledSyncAt = "2026-12-09T17:00:00Z";

	function render(latestRun: SyncRunDto | null) {
		renderWithProviders(<StatusBarView latestRun={latestRun} error={null} now={now} timeZone={TEST_TIME_ZONE} nextScheduledSyncAt={nextScheduledSyncAt} />);
	}
});

describe("StatusBarView sync details", () => {
	const nextScheduledSyncAt = "2026-12-09T17:00:00Z";
	const partial = run({
		status: "partial",
		error: "3 failures; first: Transport at respiration 2026-12-08",
		windowFrom: "2026-12-03",
		windowTo: "2026-12-09",
		resumeFrom: "2026-12-07",
		failures: 3,
		failedEndpoints: [
			{ section: "daily", name: "respiration", failed: 1 },
			{ section: "activities", name: "activities", failed: 2 },
		],
	});
	const blocked = run({
		status: "failed",
		trigger: "manual",
		error: "Blocked at stats_and_body 2026-12-11",
		windowFrom: "2026-12-05",
		windowTo: "2026-12-11",
		failures: 1,
		coolDownUntil: "2026-12-09T14:30:00Z",
	});

	function show(latestRun: SyncRunDto, next: string | null = nextScheduledSyncAt, timeZone = TEST_TIME_ZONE) {
		renderWithProviders(<StatusBarView latestRun={latestRun} error={null} now={now} timeZone={timeZone} nextScheduledSyncAt={next} />);
	}

	it("makes the pill a button named by its status text", () => {
		show(partial);

		expect(screen.getByRole("button", { name: "Sync partly done · 2 h ago" })).toHaveAttribute("title", "2026-12-09 04:00 PST: 3 failures; first: Transport at respiration 2026-12-08");
		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
	});

	it("opens the last sync of a partial run on a tap", async () => {
		show(partial);

		await userEvent.click(screen.getByRole("button", { name: /Sync partly done/ }));

		const sheet = screen.getByRole("dialog", { name: "Last sync" });
		expect(within(sheet).getByText("Sync partly done · schedule")).toBeInTheDocument();
		expect(within(sheet).getByText("2026-12-09 03:59 PST")).toBeInTheDocument();
		expect(within(sheet).getByText("2026-12-09 04:00 PST (1m)")).toBeInTheDocument();
		expect(within(sheet).getByText("Thu, Dec 3 – Wed, Dec 9")).toBeInTheDocument();
		expect(within(sheet).getByText("3 daily payloads, 1 activity added")).toBeInTheDocument();
		expect(within(sheet).getByText("3 calls failed. The first: The connection to Garmin failed or timed out at respiration for 2026-12-08.")).toBeInTheDocument();
		expect(within(sheet).getByText("3 failures; first: Transport at respiration 2026-12-08")).toHaveClass("font-mono");
		expect(within(sheet).getByText("respiration: 1 failed")).toBeInTheDocument();
		expect(within(sheet).queryByText("Failed steps")).not.toBeInTheDocument();
		expect(within(sheet).getByText("activities: 2 failed")).toBeInTheDocument();
		expect(within(sheet).getByText("Next run resumes from Mon, Dec 7")).toBeInTheDocument();
		expect(within(sheet).queryByText(/paused until/)).not.toBeInTheDocument();
	});

	it("lists the stored failed steps instead of the failed endpoints, and how many more were not stored", async () => {
		show(
			run({
				status: "partial",
				error: "5 failures; first: ServerError at hrv 2026-12-08",
				failures: 5,
				failedEndpoints: [{ section: "daily", name: "hrv", failed: 2 }],
				failedSteps: [
					{ endpoint: "hrv", day: "2026-12-08", kind: "ServerError", status: 503 },
					{ endpoint: "hrv", day: "2026-12-07", kind: "ServerError", status: 503 },
					{ endpoint: "sleep", day: "2026-12-07", kind: "Transport", status: null },
				],
			}),
		);

		await userEvent.click(screen.getByRole("button", { name: /Sync partly done/ }));

		const sheet = screen.getByRole("dialog", { name: "Last sync" });
		expect(within(sheet).getByText("Failed steps")).toBeInTheDocument();
		expect(within(sheet).getByText("hrv: server error (HTTP 503) · Mon, Dec 7 – Tue, Dec 8")).toBeInTheDocument();
		expect(within(sheet).getByText("sleep: connection failed or timed out · Mon, Dec 7")).toBeInTheDocument();
		expect(within(sheet).getByText("and 2 more not stored")).toHaveClass("text-muted");
		expect(within(sheet).queryByText("Failed endpoints")).not.toBeInTheDocument();
		expect(within(sheet).queryByText("hrv: 2 failed")).not.toBeInTheDocument();
	});

	it("opens a failed run with the pause that is still running, and says when it is over", async () => {
		show(blocked);

		await userEvent.click(screen.getByRole("button", { name: /Sync failed/ }));

		const sheet = screen.getByRole("dialog", { name: "Last sync" });
		expect(within(sheet).getByText("Garmin answered stats_and_body for 2026-12-11 with an HTML error page; Garmin calls stop for 30 minutes.")).toBeInTheDocument();
		expect(within(sheet).getByText("Garmin calls paused until 2026-12-09 06:30 PST")).toBeInTheDocument();
		expect(within(sheet).queryByText(/resumes from/)).not.toBeInTheDocument();
	});

	it("marks a pause that has passed", async () => {
		show({ ...blocked, coolDownUntil: "2026-12-09T13:00:00Z" });

		await userEvent.click(screen.getByRole("button", { name: /Sync failed/ }));

		expect(screen.getByText("Garmin calls paused until 2026-12-09 05:00 PST (over)")).toBeInTheDocument();
	});

	it("shows only the start and the window of a running sync, with a dash for a missing window", async () => {
		show(run({ status: "running", finishedAt: null, startedAt: "2026-12-09T13:55:00Z" }));

		await userEvent.click(screen.getByRole("button", { name: /Sync running/ }));

		const sheet = screen.getByRole("dialog", { name: "Last sync" });
		expect(within(sheet).getByText("2026-12-09 05:55 PST")).toBeInTheDocument();
		expect(within(sheet).getByText("—")).toBeInTheDocument();
		expect(within(sheet).queryByText("Finished")).not.toBeInTheDocument();
		expect(within(sheet).queryByText("Stored")).not.toBeInTheDocument();
	});

	it("explains a skipped run without an error", async () => {
		show(run({ status: "skipped", error: null }));

		await userEvent.click(screen.getByRole("button", { name: /Sync skipped/ }));

		expect(screen.getByText("Skipped: Garmin is not connected.")).toBeInTheDocument();
	});

	it("shows when the next scheduled run is due in the configured zone", async () => {
		show(partial);

		await userEvent.click(screen.getByRole("button", { name: /Sync partly done/ }));

		expect(within(screen.getByRole("dialog", { name: "Last sync" })).getByText("2026-12-09 09:00 PST")).toBeInTheDocument();
	});

	it("shows the next scheduled run in another zone, whatever the runner's zone is", async () => {
		show(partial, nextScheduledSyncAt, "Europe/Berlin");

		await userEvent.click(screen.getByRole("button", { name: /Sync partly done/ }));

		expect(within(screen.getByRole("dialog", { name: "Last sync" })).getByText("2026-12-09 18:00 GMT+1")).toBeInTheDocument();
	});

	it("marks a next scheduled run that is not after now as due", async () => {
		show(partial, "2026-12-09T13:30:00Z");

		await userEvent.click(screen.getByRole("button", { name: /Sync partly done/ }));

		expect(screen.getByText("2026-12-09 05:30 PST (due)")).toBeInTheDocument();
	});

	it("hides the next scheduled run while the status is unknown", async () => {
		show(partial, null);

		await userEvent.click(screen.getByRole("button", { name: /Sync partly done/ }));

		expect(screen.queryByText("Next scheduled run")).not.toBeInTheDocument();
	});

	it("shows the next scheduled run of a running sync", async () => {
		show(run({ status: "running", finishedAt: null, startedAt: "2026-12-09T13:55:00Z" }));

		await userEvent.click(screen.getByRole("button", { name: /Sync running/ }));

		const sheet = screen.getByRole("dialog", { name: "Last sync" });
		expect(within(sheet).getByText("Next scheduled run")).toBeInTheDocument();
		expect(within(sheet).getByText("2026-12-09 09:00 PST")).toBeInTheDocument();
	});

	it("closes on Escape and gives the focus back to the pill", async () => {
		show(partial);
		const pill = screen.getByRole("button", { name: /Sync partly done/ });
		await userEvent.click(pill);
		expect(screen.getByRole("dialog")).toBeInTheDocument();

		await userEvent.keyboard("{Escape}");

		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
		expect(pill).toHaveFocus();
	});

	it("keeps the plain pills of the states without a run", () => {
		renderWithProviders(<StatusBarView latestRun={null} error={null} now={now} timeZone={TEST_TIME_ZONE} nextScheduledSyncAt={nextScheduledSyncAt} />);

		expect(screen.queryByRole("button")).not.toBeInTheDocument();
	});
});

describe("StatusBar", () => {
	afterEach(() => {
		vi.useRealTimers();
		vi.restoreAllMocks();
	});

	it("reads the newest sync run from the base path", async () => {
		const fetchMock = routeFetch(() => new Response(JSON.stringify([run({ status: "stub" })])));

		renderWithProviders(<StatusBar />);

		expect(await screen.findByText(/Sync stub, Garmin not contacted/)).toBeInTheDocument();
		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/sync/runs?limit=5");
	});

	it("shows the run that started the cool-down behind a cool-down skip, and says the latest attempt was skipped", async () => {
		vi.useFakeTimers({ toFake: ["Date"], now });
		const blocked = run({ id: 5, status: "failed", error: "Blocked at stats_and_body 2026-12-11", failedEndpoints: [{ section: "daily", name: "stats_and_body", failed: 1 }], coolDownUntil: "2026-12-09T14:30:00Z" });
		const skip = run({ id: 6, trigger: "manual", status: "skipped", error: "CoolingDown", startedAt: "2026-12-09T13:00:00Z", finishedAt: "2026-12-09T13:00:00Z" });
		routeFetch(() => new Response(JSON.stringify([skip, blocked])));
		renderWithProviders(<StatusBar />);

		const pill = await screen.findByRole("button", { name: "Sync failed · 2 h ago, latest attempt skipped" });
		expect(pill).toHaveAttribute("title", "2026-12-09 04:00 PST: Blocked at stats_and_body 2026-12-11 (latest attempt skipped)");
		await userEvent.click(pill);

		const sheet = screen.getByRole("dialog", { name: "Last sync" });
		expect(within(sheet).getByText("Garmin answered stats_and_body for 2026-12-11 with an HTML error page; Garmin calls stop for 30 minutes.")).toBeInTheDocument();
		expect(within(sheet).getByText("Blocked at stats_and_body 2026-12-11")).toBeInTheDocument();
		expect(within(sheet).getByText("stats_and_body: 1 failed")).toBeInTheDocument();
		expect(within(sheet).getByText("Garmin calls paused until 2026-12-09 06:30 PST")).toBeInTheDocument();
		expect(within(sheet).getByText("Skipped at 2026-12-09 05:00 PST: Skipped: Garmin calls are paused after a rate limit, a block or an outage.")).toBeInTheDocument();
	});

	// passes-at-base: locks that a plain newest run shows as before
	it("shows a plain newest run as it is, without a skipped-attempt line", async () => {
		vi.useFakeTimers({ toFake: ["Date"], now });
		routeFetch(() => new Response(JSON.stringify([run({ id: 6, status: "failed", error: "Abandoned" }), run({ id: 5 })])));
		renderWithProviders(<StatusBar />);

		await userEvent.click(await screen.findByRole("button", { name: "Sync failed · 2 h ago" }));

		expect(screen.queryByText("Latest attempt")).not.toBeInTheDocument();
	});

	// passes-at-base: locks the fallback when no cool-down cause is found
	it("keeps the skip itself when no read run started a cool-down", async () => {
		vi.useFakeTimers({ toFake: ["Date"], now });
		routeFetch(() => new Response(JSON.stringify([run({ id: 6, status: "skipped", error: "CoolingDown" }), run({ id: 5 })])));
		renderWithProviders(<StatusBar />);

		expect(await screen.findByRole("button", { name: "Sync skipped · 2 h ago" })).toBeInTheDocument();
	});

	it("shows No sync yet for an empty list", async () => {
		routeFetch(() => new Response("[]"));

		renderWithProviders(<StatusBar />);

		expect(await screen.findByText("No sync yet")).toBeInTheDocument();
	});

	it("opens the sheet from the polled run without another request", async () => {
		const fetchMock = routeFetch(() => new Response(JSON.stringify([run({ status: "failed", error: "Abandoned" })])));
		renderWithProviders(<StatusBar />);
		const pill = await screen.findByRole("button", { name: /Sync failed/ });
		await vi.waitFor(() => expect(fetchMock.mock.calls.map((call) => String(call[0]))).toContain(statusUrl));
		const before = fetchMock.mock.calls.length;

		await userEvent.click(pill);

		expect(screen.getByText("The run was interrupted before it could record its end.")).toBeInTheDocument();
		expect(fetchMock.mock.calls.length).toBe(before);
	});

	it("shows the next scheduled run from the status in the sheet", async () => {
		vi.useFakeTimers({ toFake: ["Date"], now });
		routeFetch(() => new Response(JSON.stringify([run({})])));
		renderWithProviders(<StatusBar />);

		await userEvent.click(await screen.findByRole("button", { name: /Synced/ }));

		expect(await screen.findByText("2026-12-09 09:00 PST")).toBeInTheDocument();
	});

	it("hides the next scheduled run when the status cannot be read", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => (String(input) === statusUrl ? new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }) : new Response(JSON.stringify([run({})]))));
		renderWithProviders(<StatusBar />);

		await userEvent.click(await screen.findByRole("button", { name: /Synced/ }));

		expect(screen.getByRole("dialog", { name: "Last sync" })).toBeInTheDocument();
		expect(screen.queryByText("Next scheduled run")).not.toBeInTheDocument();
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
		const fetchMock = routeFetch(() => new Response(JSON.stringify([run({ finishedAt: "2026-12-09T12:00:00Z" })])));

		const view = renderWithProviders(<StatusBar />);
		expect(await screen.findByText("Synced · 5 min ago")).toBeInTheDocument();

		await act(async () => {
			vi.advanceTimersByTime(60_000);
		});
		expect(screen.getByText("Synced · 6 min ago")).toBeInTheDocument();

		view.unmount();
		expect(vi.getTimerCount()).toBe(0);
		expect(fetchMock).toBeDefined();
	});

	it("re-reads the status every 60 s", async () => {
		vi.useFakeTimers({ toFake: ["setInterval", "clearInterval", "Date"], now: new Date("2026-12-09T12:05:00Z") });
		const fetchMock = routeFetch(() => new Response(JSON.stringify([run({})])));
		renderWithProviders(<StatusBar />);
		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		const statusReads = () => fetchMock.mock.calls.filter((call) => String(call[0]) === statusUrl).length;
		await vi.waitFor(() => expect(statusReads()).toBe(1));

		await act(async () => {
			vi.advanceTimersByTime(60_000);
		});

		await vi.waitFor(() => expect(statusReads()).toBe(2));
		expect(runCalls(fetchMock).length).toBeGreaterThanOrEqual(1);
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
		routeFetch((n) => new Response(JSON.stringify(answers[Math.min(n, 1)])));

		mountWithClient(client);
		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
		await client.refetchQueries({ queryKey: ["sync-runs"] });

		await vi.waitFor(() =>
			expect(invalidate.mock.calls.map((call) => (call[0]?.queryKey as string[])[0])).toEqual(["throttle", "summary", "weekly", "runs", "strength", "wellness", "sync-runs", "garmin-auth", "activities", "hypotheses"]),
		);
	});

	it("does not refresh anything on the first load", async () => {
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		routeFetch(() => new Response(JSON.stringify([run({ id: 7 })])));

		mountWithClient(client);

		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
	});

	it("refreshes once when the first run appears already finished after an empty list", async () => {
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		routeFetch((n) => new Response(JSON.stringify(n === 0 ? [] : [run({ id: 1 })])));

		mountWithClient(client);
		expect(await screen.findByText("No sync yet")).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
		await client.refetchQueries({ queryKey: ["sync-runs"] });

		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		await vi.waitFor(() => expect(invalidate).toHaveBeenCalledTimes(10));
	});

	it("does not count a failed read as an empty list", async () => {
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		routeFetch((n) => (n === 0 ? new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }) : new Response(JSON.stringify([run({ id: 1 })]))));

		mountWithClient(client);
		expect(await screen.findByText("Sync status unavailable")).toBeInTheDocument();
		await client.refetchQueries({ queryKey: ["sync-runs"] });

		expect(await screen.findByText(/Synced/)).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
	});
});
