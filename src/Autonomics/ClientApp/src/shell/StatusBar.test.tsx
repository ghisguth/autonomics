import { screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { SyncRunDto } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { StatusBar, StatusBarView } from "./StatusBar";

const now = new Date("2026-12-09T14:00:00Z");

function run(overrides: Partial<SyncRunDto>): SyncRunDto {
	return { id: 7, trigger: "schedule", status: "succeeded", startedAt: "2026-12-09T11:59:00Z", finishedAt: "2026-12-09T12:00:00Z", dailyUpserts: 3, activitiesAdded: 1, error: null, ...overrides };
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

	it("says when there was no sync yet", () => {
		render(null);

		expect(screen.getByText("No sync yet")).toBeInTheDocument();
		expect(screen.queryByText(/ago/)).not.toBeInTheDocument();
	});

	it("says when the status is unavailable and why", () => {
		renderWithProviders(<StatusBarView latestRun={null} error={new Error("No database is configured.")} now={now} />);

		const text = screen.getByText("Sync status unavailable");
		expect(text.parentElement).toHaveAttribute("title", "No database is configured.");
		expect(screen.queryByText("No sync yet")).not.toBeInTheDocument();
	});

	function render(latestRun: SyncRunDto | null) {
		renderWithProviders(<StatusBarView latestRun={latestRun} error={null} now={now} />);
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
