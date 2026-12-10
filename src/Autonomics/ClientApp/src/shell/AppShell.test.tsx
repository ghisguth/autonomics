import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { AppShell } from "./AppShell";

describe("AppShell", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("[]"));
	});
	afterEach(() => vi.restoreAllMocks());

	it("scrolls the active tab into view on mount and after every navigation", async () => {
		renderWithProviders(<AppShell />, "/runs");
		const scroll = vi.mocked(Element.prototype.scrollIntoView);

		expect(scroll).toHaveBeenCalledTimes(1);
		expect(scroll.mock.contexts[0]).toBe(screen.getByRole("link", { name: "Runs" }));
		expect(scroll).toHaveBeenLastCalledWith({ block: "nearest", inline: "nearest" });

		await userEvent.click(screen.getByRole("link", { name: "Summary" }));

		expect(scroll).toHaveBeenCalledTimes(2);
		expect(scroll.mock.contexts[1]).toBe(screen.getByRole("link", { name: "Summary" }));
	});

	// Class only: jsdom has no layout, the browser evidence in docs/features/runs/M1.37/proof.md is the proof.
	it("lets the name shrink first so the header row never wraps on a phone", () => {
		renderWithProviders(<AppShell />, "/runs");

		expect(screen.getByText("Autonomics")).toHaveClass("min-w-0", "flex-1", "truncate");
	});

	it("shows the range button on the dashboard and not on Settings", () => {
		const view = renderWithProviders(<AppShell />, "/");
		expect(screen.getByRole("button", { name: /^Change date range/ })).toBeInTheDocument();

		view.unmount();
		renderWithProviders(<AppShell />, "/settings");
		expect(screen.queryByRole("button", { name: /^Change date range/ })).not.toBeInTheDocument();
	});
});
