import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { StatusResponse } from "../api/types";
import { useToday } from "../dateRange/useToday";
import { useTimeZone } from "../dateRange/timeZone";
import { createQueryClient, statusQuery } from "../api/queries";
import { QueryClientProvider } from "@tanstack/react-query";
import { TimeZoneGate } from "./TimeZoneGate";
import { json } from "./testFixtures";

const status: StatusResponse = {
	application: "Autonomics",
	version: "1.0.0+test",
	commit: null,
	environment: "Development",
	serverTimeUtc: "2026-12-08T12:00:00Z",
	database: "reachable",
	blobDatabase: "notConfigured",
	timeZone: "Europe/Berlin",
	today: "2026-12-08",
	nextScheduledSyncAt: "2026-11-18T23:00:00.000Z",
};

function Child() {
	return <p>zone {useTimeZone()}</p>;
}

function TodayChild() {
	return <p>today {useToday()}</p>;
}

function renderGate() {
	return render(
		<QueryClientProvider client={createQueryClient(false)}>
			<TimeZoneGate>
				<Child />
			</TimeZoneGate>
		</QueryClientProvider>,
	);
}

describe("TimeZoneGate", () => {
	afterEach(() => {
		vi.restoreAllMocks();
		vi.useRealTimers();
	});

	it("renders none of its children while the status is pending", () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(() => new Promise<Response>(() => {}));

		renderGate();

		expect(screen.getByText("Loading…")).toBeInTheDocument();
		expect(screen.queryByText(/zone/)).not.toBeInTheDocument();
	});

	it("provides the published zone to its children", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => json(status));

		renderGate();

		expect(await screen.findByText("zone Europe/Berlin")).toBeInTheDocument();
	});

	it("says the API is unreachable when the status fails", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("", { status: 503 }));

		renderGate();

		expect(await screen.findByText(/API unreachable/)).toBeInTheDocument();
		expect(screen.queryByText(/zone/)).not.toBeInTheDocument();
	});

	it("keeps its children when a later status refetch fails", async () => {
		const client = createQueryClient(false);
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => json(status));
		render(
			<QueryClientProvider client={client}>
				<TimeZoneGate>
					<Child />
				</TimeZoneGate>
			</QueryClientProvider>,
		);
		await screen.findByText("zone Europe/Berlin");

		fetchMock.mockImplementation(async () => new Response("", { status: 503 }));
		await client.refetchQueries({ queryKey: statusQuery().queryKey });

		await act(() => new Promise((resolve) => setTimeout(resolve, 0)));

		expect(client.getQueryState(statusQuery().queryKey)?.status).toBe("error");
		expect(screen.getByText("zone Europe/Berlin")).toBeInTheDocument();
		expect(screen.queryByText(/API unreachable/)).not.toBeInTheDocument();
	});

	it("refetches on its own after a failed first load and then renders the app", async () => {
		vi.useFakeTimers();
		try {
			const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("", { status: 503 }));
			renderGate();
			await act(() => vi.advanceTimersByTimeAsync(0));
			expect(screen.getByText(/API unreachable/)).toBeInTheDocument();

			fetchMock.mockImplementation(async () => json(status));
			await act(() => vi.advanceTimersByTimeAsync(5000));
			await act(() => vi.advanceTimersByTimeAsync(100));

			expect(screen.getByText("zone Europe/Berlin")).toBeInTheDocument();
		} finally {
			vi.useRealTimers();
		}
	});

	it("retries at once when Retry is pressed", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("", { status: 503 }));
		renderGate();
		await screen.findByText(/API unreachable/);
		const calls = fetchMock.mock.calls.length;

		fetchMock.mockImplementation(async () => json(status));
		fireEvent.click(screen.getByRole("button", { name: "Retry" }));

		expect(await screen.findByText("zone Europe/Berlin")).toBeInTheDocument();
		expect(fetchMock.mock.calls.length).toBeGreaterThan(calls);
	});

	it("moves today to the server's day when a refetched status reports the day after", async () => {
		vi.useFakeTimers({ toFake: ["Date"] });
		vi.setSystemTime(new Date("2026-12-16T06:30:00Z"));
		const client = createQueryClient(false);
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => json({ ...status, timeZone: "America/Los_Angeles", today: "2026-12-15" }));
		render(
			<QueryClientProvider client={client}>
				<TimeZoneGate>
					<TodayChild />
				</TimeZoneGate>
			</QueryClientProvider>,
		);
		expect(await screen.findByText("today 2026-12-15")).toBeInTheDocument();

		fetchMock.mockImplementation(async () => json({ ...status, timeZone: "America/Los_Angeles", today: "2026-12-16" }));
		await client.refetchQueries({ queryKey: statusQuery().queryKey });
		await act(() => new Promise((resolve) => setTimeout(resolve, 0)));

		expect(await screen.findByText("today 2026-12-16")).toBeInTheDocument();
	});

	it("names a zone Intl does not know instead of throwing", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => json({ ...status, timeZone: "Pacific Standard Time" }));

		renderGate();

		expect(await screen.findByText("Unknown time zone: Pacific Standard Time")).toBeInTheDocument();
		expect(screen.queryByText(/^zone/)).not.toBeInTheDocument();
	});
});
