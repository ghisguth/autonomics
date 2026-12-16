import { screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { SummaryPage } from "./SummaryPage";
import { summary, weeks } from "./testFixtures";

const url = "/summary?from=2026-08-14&to=2026-11-18";
const digestObservation = { topic: "hrv", text: "HRV averaged 60.0 ms, 20% above the previous 4 weeks (50.0 ms)", value: 60, baseline: 50 } as const;

describe("SummaryPage", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const requested = String(input);
			if (requested === "/autonomics/api/summary?from=2026-08-14&to=2026-11-18") {
				return new Response(JSON.stringify(summary));
			}

			return requested === "/autonomics/api/weekly?from=2026-08-14&to=2026-11-18"
				? new Response(JSON.stringify({ from: "2026-08-14", to: "2026-11-18", weeks, digestWeekStart: "2026-11-09", digest: [digestObservation], review: null }))
				: new Response("", { status: 404 });
		});
	});
	afterEach(() => vi.restoreAllMocks());

	it("fetches the summary and the weeks for the URL range and shows both", async () => {
		renderWithProviders(<SummaryPage />, url);

		expect(screen.getByText(/Loading the summary/)).toBeInTheDocument();
		expect(await screen.findByRole("group", { name: "Avg HRV" })).toHaveTextContent("48.5 ms");
		expect(await screen.findByRole("group", { name: "Weekly review" })).toBeInTheDocument();
		const table = await screen.findByRole("table", { name: "Weekly rollups" });
		expect(within(table).getAllByRole("row")).toHaveLength(4);
		expect(
			vi
				.mocked(fetch)
				.mock.calls.map((call) => String(call[0]))
				.sort(),
		).toEqual(["/autonomics/api/summary?from=2026-08-14&to=2026-11-18", "/autonomics/api/weekly?from=2026-08-14&to=2026-11-18"]);
	});

	it("renders the API's review in the strip", async () => {
		vi.mocked(fetch).mockImplementation(async (input) =>
			String(input).includes("/api/weekly")
				? new Response(
						JSON.stringify({
							from: "2026-08-14",
							to: "2026-11-18",
							weeks,
							digestWeekStart: "2026-11-09",
							digest: [],
							review: { weekStart: "2026-08-17", baselineWeeks: 1, metrics: [{ metric: "totalLoad", value: 600, change: 100, mean: 500 }] },
						}),
					)
				: new Response(JSON.stringify(summary)),
		);
		renderWithProviders(<SummaryPage />, url);

		expect(await screen.findByRole("group", { name: "Weekly review" })).toHaveTextContent("week of Aug 17");
		expect(screen.getByRole("group", { name: "Total load" })).toHaveTextContent("Total load600.0+100.0mean of the 1 week before: 500.0");
	});

	it("shows the digest above the cards", async () => {
		renderWithProviders(<SummaryPage />, url);

		const region = await screen.findByRole("region", { name: "Weekly digest" });
		const card = await screen.findByRole("group", { name: "Avg HRV" });
		expect(region.compareDocumentPosition(card) & Node.DOCUMENT_POSITION_FOLLOWING).not.toBe(0);
		expect(region).toHaveTextContent("HRV averaged 60.0 ms, 20% above the previous 4 weeks (50.0 ms)");
	});

	// passes-at-base: an empty digest renders nothing
	it("shows no digest when the week is quiet", async () => {
		vi.mocked(fetch).mockImplementation(async (input) =>
			String(input).includes("/api/weekly") ? new Response(JSON.stringify({ from: "2026-08-14", to: "2026-11-18", weeks, digestWeekStart: "2026-11-09", digest: [], review: null })) : new Response(JSON.stringify(summary)),
		);
		renderWithProviders(<SummaryPage />, url);

		expect(await screen.findByRole("group", { name: "Weekly review" })).toBeInTheDocument();
		expect(screen.queryByRole("region", { name: "Weekly digest" })).toBeNull();
	});

	it("says why the summary is unavailable", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured.", status: 503 }), { status: 503 }));

		renderWithProviders(<SummaryPage />, url);

		expect(await screen.findByRole("alert")).toHaveTextContent("Summary unavailable: No database is configured.");
	});

	it("says so when only the weekly rollups fail", async () => {
		vi.mocked(fetch).mockImplementation(async (input) => (String(input).includes("/api/weekly") ? new Response(JSON.stringify({ title: "Range too long.", status: 400 }), { status: 400 }) : new Response(JSON.stringify(summary))));

		renderWithProviders(<SummaryPage />, url);

		expect(await screen.findByRole("alert")).toHaveTextContent("Summary unavailable: Range too long.");
	});
});
