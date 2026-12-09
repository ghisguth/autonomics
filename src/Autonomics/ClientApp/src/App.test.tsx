import { render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import App from "./App";
import type { StatusResponse } from "./api/types";

const status: StatusResponse = {
	application: "Autonomics",
	version: "1.0.0+test",
	environment: "Development",
	serverTimeUtc: "2026-12-08T12:00:00Z",
	database: "reachable",
	blobDatabase: "notConfigured",
};

describe("App", () => {
	afterEach(() => vi.restoreAllMocks());

	it("shows the API status fetched from the base path", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(JSON.stringify(status)));

		render(<App />);

		expect(await screen.findByText("1.0.0+test")).toBeInTheDocument();
		expect(screen.getByText("reachable")).toBeInTheDocument();
		expect(screen.getByText("not configured")).toBeInTheDocument();
		expect(fetchMock).toHaveBeenCalledWith("/autonomics/api/status", expect.anything());
	});

	it("says when the API is unreachable", async () => {
		vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("", { status: 503 }));

		render(<App />);

		expect(await screen.findByText(/API unreachable/)).toBeInTheDocument();
	});
});
