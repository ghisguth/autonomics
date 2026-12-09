import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "./App";
import { createQueryClient } from "./api/queries";
import type { StatusResponse } from "./api/types";
import { greenDay } from "./throttle/testFixtures";

const status: StatusResponse = {
	application: "Autonomics",
	version: "1.0.0+test",
	environment: "Development",
	serverTimeUtc: "2026-12-08T12:00:00Z",
	database: "reachable",
	blobDatabase: "notConfigured",
};

function renderAt(url: string) {
	history.pushState(null, "", url);
	return render(<App client={createQueryClient(false)} />);
}

describe("App", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const url = String(input);
			return new Response(url.endsWith("/api/status") ? JSON.stringify(status) : url.endsWith("/api/throttle") ? JSON.stringify(greenDay) : "[]");
		});
	});
	afterEach(() => vi.restoreAllMocks());

	it("shows the service info fetched from the base path in the footer", async () => {
		renderAt("/autonomics/");

		const footer = screen.getByRole("contentinfo");
		expect(await within(footer).findByText("1.0.0+test")).toBeInTheDocument();
		expect(within(footer).getByText("reachable")).toBeInTheDocument();
		expect(within(footer).getByText("not configured")).toBeInTheDocument();
		expect(fetch).toHaveBeenCalledWith("/autonomics/api/status", expect.anything());
	});

	it("shows the sync status and the shell controls in the header", async () => {
		renderAt("/autonomics/");

		expect(await screen.findByText("No sync yet")).toBeInTheDocument();
		expect(fetch).toHaveBeenCalledWith("/autonomics/api/sync/runs?limit=1", expect.anything());
		expect(screen.getByRole("button", { name: "Upload FitIndex CSV" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Switch to dark theme" })).toBeInTheDocument();
	});

	it("says when the API is unreachable", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("", { status: 503 }));

		renderAt("/autonomics/");

		expect(await screen.findByText(/API unreachable/)).toBeInTheDocument();
	});

	it.each([
		["/autonomics/summary", "Summary"],
		["/autonomics/runs", "Runs"],
		["/autonomics/strength", "Strength"],
		["/autonomics/wellness", "Wellness"],
		["/autonomics/body", "Body"],
	])("renders %s as a placeholder page inside the shell", (url, heading) => {
		renderAt(url);

		expect(screen.getByRole("heading", { level: 1, name: heading })).toBeInTheDocument();
		expect(screen.getByText("Not built yet")).toBeInTheDocument();
		expect(screen.getByRole("link", { name: heading })).toHaveAttribute("aria-current", "page");
	});

	it("renders the dashboard with the Readiness Throttle first", async () => {
		renderAt("/autonomics/");

		expect(screen.getByRole("heading", { level: 1, name: "Dashboard" })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Dashboard" })).toHaveAttribute("aria-current", "page");
		expect(await screen.findByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
		expect(screen.queryByText("Not built yet")).not.toBeInTheDocument();
	});

	it("marks only the current nav link", () => {
		renderAt("/autonomics/runs");

		expect(screen.getByRole("link", { name: "Runs" })).toHaveAttribute("aria-current", "page");
		expect(screen.getByRole("link", { name: "Dashboard" })).not.toHaveAttribute("aria-current");
	});

	it("renders Page not found with a link back to the dashboard", async () => {
		renderAt("/autonomics/nowhere");

		expect(screen.getByRole("heading", { name: "Page not found" })).toBeInTheDocument();
		await userEvent.click(screen.getByRole("link", { name: "Go to Dashboard" }));
		expect(screen.getByRole("heading", { level: 1, name: "Dashboard" })).toBeInTheDocument();
		expect(window.location.pathname).toBe("/autonomics");
	});

	it("shows the range from the URL and keeps it on nav links", async () => {
		renderAt("/autonomics/runs?range=30d&tab=a");

		expect(screen.getByRole("heading", { level: 1, name: "Runs" })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Runs" })).toHaveAttribute("aria-current", "page");
		expect(screen.getByRole("combobox", { name: "Date range" })).toHaveDisplayValue("Last 30 days");

		await userEvent.click(screen.getByRole("link", { name: "Summary" }));

		expect(window.location.pathname).toBe("/autonomics/summary");
		expect(window.location.search).toBe("?range=30d");
	});

	it("renders the settings form on /settings", async () => {
		renderAt("/autonomics/settings");

		expect(screen.getByRole("heading", { level: 1, name: "Settings" })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Settings" })).toHaveAttribute("aria-current", "page");
		expect(screen.queryByText("Not built yet")).not.toBeInTheDocument();
	});

	it("hides the range control on Settings", () => {
		renderAt("/autonomics/settings");

		expect(screen.queryByRole("combobox", { name: "Date range" })).not.toBeInTheDocument();
	});

	it("shows the range control on the dashboard", () => {
		renderAt("/autonomics/");

		expect(screen.getByRole("combobox", { name: "Date range" })).toHaveDisplayValue("Last 90 days");
	});
});
