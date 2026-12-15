import { screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { HypothesesPage } from "./HypothesesPage";
import { hypotheses } from "./testFixtures";

describe("HypothesesPage", () => {
	afterEach(() => {
		vi.restoreAllMocks();
	});

	it("says loading while the request is open", () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(() => new Promise<Response>(() => {}));

		renderWithProviders(<HypothesesPage />);

		expect(screen.getByText("Loading the hypothesis tests…")).toBeInTheDocument();
	});

	it("shows the view from the mocked /autonomics/api/hypotheses answer", async () => {
		vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(JSON.stringify(hypotheses)));

		renderWithProviders(<HypothesesPage />);

		expect(await screen.findByRole("table", { name: "Hypothesis tests" })).toBeInTheDocument();
		expect(fetch).toHaveBeenCalledWith("/autonomics/api/hypotheses", expect.anything());
	});

	it("says why the report is unavailable", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured.", status: 503 }), { status: 503 }));

		renderWithProviders(<HypothesesPage />);

		expect(await screen.findByRole("alert")).toHaveTextContent("Hypotheses unavailable: No database is configured.");
	});
});
