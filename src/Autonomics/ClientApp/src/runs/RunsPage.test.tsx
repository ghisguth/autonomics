import { screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { RunsPage } from "./RunsPage";
import { comparisons } from "./testFixtures";

const url = "/runs?from=2026-08-14&to=2026-11-18";
const requested = "/autonomics/api/runs/comparisons?from=2026-08-14&to=2026-11-18";

describe("RunsPage", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => (String(input) === requested ? new Response(JSON.stringify(comparisons)) : new Response("", { status: 404 })));
	});
	afterEach(() => vi.restoreAllMocks());

	it("fetches the comparisons for the URL range and shows one section per workout type in API order", async () => {
		renderWithProviders(<RunsPage />, url);

		expect(screen.getByText("Loading the run comparisons…")).toBeInTheDocument();
		expect(await screen.findByText("5 runs in 2 workout types")).toBeInTheDocument();
		expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual(["Threshold 4 sessions", "Long run Z2 1 session"]);
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual([requested]);
	});

	it("says why the comparisons are unavailable", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured.", status: 503 }), { status: 503 }));

		renderWithProviders(<RunsPage />, url);

		expect(await screen.findByRole("alert")).toHaveTextContent("Run comparisons unavailable: No database is configured.");
	});

	it("says so when the range has no runs", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ ...comparisons, totalRuns: 0, groups: [] })));

		renderWithProviders(<RunsPage />, url);

		expect(await screen.findByText("No runs in this range")).toBeInTheDocument();
		expect(screen.queryByRole("heading", { level: 2 })).not.toBeInTheDocument();
	});
});
