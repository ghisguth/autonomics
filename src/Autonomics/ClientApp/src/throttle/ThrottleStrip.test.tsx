import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { ThrottleStrip } from "./ThrottleStrip";
import { greenDay, redDay, throttleSettings } from "./testFixtures";

describe("ThrottleStrip", () => {
	beforeEach(() => {
		vi.useFakeTimers({ toFake: ["Date"] });
		vi.setSystemTime(new Date("2026-12-09T20:00:00Z"));
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => (String(input).includes("/api/settings") ? new Response(JSON.stringify({ throttle: throttleSettings })) : new Response(JSON.stringify([greenDay, redDay]))));
	});
	afterEach(() => {
		vi.restoreAllMocks();
		vi.useRealTimers();
	});

	it("asks for the selected range", async () => {
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		expect(await screen.findByText("2 days: 1 Green, 1 Red, 0 Unknown")).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual(["/autonomics/api/throttle/history?from=2026-11-10&to=2026-12-09", "/autonomics/api/settings"]);
	});

	it("follows a custom range", async () => {
		renderWithProviders(<ThrottleStrip />, "/?from=2026-10-01&to=2026-10-20");

		expect(await screen.findByText("2 days: 1 Green, 1 Red, 0 Unknown")).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual(["/autonomics/api/throttle/history?from=2026-10-01&to=2026-10-20", "/autonomics/api/settings"]);
	});

	it("previews the tapped day and goes back to today", async () => {
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));

		expect(await screen.findByText("Viewing Thu, Oct 15")).toBeInTheDocument();
		expect(screen.getByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
		expect(screen.getByText(/60d base 50\.1/)).toBeInTheDocument();

		await user.click(screen.getByRole("button", { name: "Back to today" }));
		expect(screen.queryByText("Viewing Thu, Oct 15")).not.toBeInTheDocument();
		expect(screen.queryByRole("heading", { name: "Condition Green" })).not.toBeInTheDocument();
	});

	it("says why the history is unavailable", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }));

		renderWithProviders(<ThrottleStrip />);

		expect(await screen.findByText("Throttle history unavailable: No database is configured.")).toBeInTheDocument();
	});
});
