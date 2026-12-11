import { act, fireEvent, screen } from "@testing-library/react";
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

	it("draws the focus ring on keyboard focus only, for the nav links and the header buttons", () => {
		renderWithProviders(<AppShell />, "/runs");

		for (const control of [
			screen.getByRole("link", { name: "Runs" }),
			screen.getByRole("button", { name: "Sync now" }),
			screen.getByRole("button", { name: "Upload FitIndex CSV" }),
			screen.getByRole("button", { name: "Export as Markdown" }),
		]) {
			expect(control).toHaveClass("outline-none", "focus-visible:outline-2", "focus-visible:outline-brand");
		}
	});

	it("has no footer on any page", () => {
		renderWithProviders(<AppShell />, "/runs");

		expect(screen.queryByRole("contentinfo")).not.toBeInTheDocument();
	});

	describe("nav scroll cue", () => {
		const layout = (scrollLeft: number) => {
			vi.spyOn(HTMLElement.prototype, "scrollWidth", "get").mockReturnValue(545);
			vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(343);
			vi.spyOn(HTMLElement.prototype, "scrollLeft", "get").mockReturnValue(scrollLeft);
		};

		it("shows a fade at the right edge while tabs are cut off, hidden on sm and wider", () => {
			layout(0);
			renderWithProviders(<AppShell />, "/runs");

			const fade = screen.getByTestId("nav-more");
			expect(fade).toHaveAttribute("aria-hidden", "true");
			expect(fade).toHaveClass("sm:hidden", "pointer-events-none");
		});

		it("drops the fade once the last tab is in view and brings it back on scrolling away", () => {
			layout(202);
			renderWithProviders(<AppShell />, "/runs");
			expect(screen.queryByTestId("nav-more")).not.toBeInTheDocument();

			layout(0);
			act(() => {
				fireEvent.scroll(screen.getByRole("navigation", { name: "Views" }));
			});
			expect(screen.getByTestId("nav-more")).toBeInTheDocument();
		});

		it("shows no fade when every tab fits", () => {
			renderWithProviders(<AppShell />, "/runs");

			expect(screen.queryByTestId("nav-more")).not.toBeInTheDocument();
		});
	});
});
