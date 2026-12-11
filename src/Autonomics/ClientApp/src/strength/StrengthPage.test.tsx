import { screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { StrengthPage } from "./StrengthPage";
import { strength } from "./testFixtures";

const url = "/strength?from=2026-08-14&to=2026-11-18";
const requested = "/autonomics/api/strength?from=2026-08-14&to=2026-11-18";

describe("StrengthPage", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => (String(input) === requested ? new Response(JSON.stringify(strength)) : new Response("", { status: 404 })));
	});
	afterEach(() => vi.restoreAllMocks());

	it("fetches the progression for the URL range and shows one section per routine in API order", async () => {
		renderWithProviders(<StrengthPage />, url);

		expect(screen.getByText("Loading the strength progression…")).toBeInTheDocument();
		expect(await screen.findByRole("group", { name: "Sets per week" })).toBeInTheDocument();
		expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual(["Full Body A 3 sessions", "Full Body B 1 session"]);
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual([requested]);
	});

	it("says why the progression is unavailable", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured.", status: 503 }), { status: 503 }));

		renderWithProviders(<StrengthPage />, url);

		expect(await screen.findByRole("alert")).toHaveTextContent("Strength progression unavailable: No database is configured.");
	});

	it("says so when the range has no session", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ ...strength, sessions: 0, spanDays: 0, sessionsPerWeek: null, totalTonnageKg: null, setsPerWeek: null, workMinutesPerWeek: null, routines: [] })));

		renderWithProviders(<StrengthPage />, url);

		expect(await screen.findByText("No strength sessions in this range")).toBeInTheDocument();
		expect(screen.queryByRole("heading", { level: 2 })).not.toBeInTheDocument();
	});
});
