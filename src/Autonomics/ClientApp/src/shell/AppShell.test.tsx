import type { ReactElement } from "react";
import { act, fireEvent, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { Route, Routes } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { AppShell } from "./AppShell";

/** A page whose render throws, as a rejected lazy chunk import does after a redeploy. */
function ThrowingPage(): ReactElement {
	throw new Error("Failed to fetch dynamically imported module");
}

function HomePage(): ReactElement {
	return <h1>Dashboard home</h1>;
}

/** The shell over two routes: `/settings` throws, `/` renders. */
function shellWithFailingRoute(): ReactElement {
	return (
		<Routes>
			<Route element={<AppShell />}>
				<Route path="/" element={<HomePage />} />
				<Route path="/settings" element={<ThrowingPage />} />
			</Route>
		</Routes>
	);
}

describe("AppShell", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("[]"));
	});
	afterEach(() => {
		vi.restoreAllMocks();
		vi.unstubAllGlobals();
	});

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
		expect(screen.getByRole("group", { name: "Range" })).toBeInTheDocument();

		view.unmount();
		renderWithProviders(<AppShell />, "/settings");
		expect(screen.queryByRole("button", { name: /^Change date range/ })).not.toBeInTheDocument();
		expect(screen.queryByRole("group", { name: "Range" })).not.toBeInTheDocument();
	});

	// Class only, like the test above: the row structure is the proof, no font metrics or layout measurement.
	it("places the range controls inline on the tabs row and wraps without shrinking the nav", () => {
		renderWithProviders(<AppShell />, "/");

		const nav = screen.getByRole("navigation", { name: "Views" });
		const group = screen.getByRole("group", { name: "Range" });
		const navWrapper = nav.parentElement;
		const navRow = navWrapper?.parentElement;
		expect(navRow).toHaveClass("mx-auto", "max-w-6xl", "px-4", "flex-wrap");
		expect(navRow).not.toHaveClass("sm:flex-nowrap");
		expect(navWrapper).toHaveClass("w-full", "min-w-0", "flex-none", "sm:w-auto", "sm:max-w-full", "sm:shrink-0");
		expect(navWrapper).not.toHaveClass("sm:flex-1");
		expect(nav).toHaveClass("gap-1", "sm:gap-0");
		expect(screen.getByRole("link", { name: "Dashboard" })).toHaveClass("px-3", "sm:px-2.5", "border-brand");
		expect(screen.getByRole("link", { name: "Settings" })).toHaveClass("px-3", "sm:px-2.5", "border-transparent");
		expect(navRow).toContainElement(group);
		const pickerWrapper = group.parentElement;
		expect(pickerWrapper).not.toBe(navRow);
		expect(pickerWrapper?.parentElement).toBe(navRow);
		expect(pickerWrapper).toHaveClass("ml-auto", "hidden", "sm:block");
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

	describe("page failure boundary", () => {
		it("shows a Reload fallback when the page below the shell throws", () => {
			renderWithProviders(shellWithFailingRoute(), "/settings");

			expect(screen.getByText(/failed to load/i)).toBeInTheDocument();
			expect(screen.getByRole("button", { name: "Reload" })).toBeInTheDocument();
		});

		it("reloads the app from the fallback's button", () => {
			const reload = vi.fn();
			vi.stubGlobal("location", { ...window.location, reload });
			renderWithProviders(shellWithFailingRoute(), "/settings");

			fireEvent.click(screen.getByRole("button", { name: "Reload" }));
			expect(reload).toHaveBeenCalledTimes(1);
		});

		it("resets the fallback on navigation so a nav click renders the new route", async () => {
			renderWithProviders(shellWithFailingRoute(), "/settings");
			expect(screen.getByRole("button", { name: "Reload" })).toBeInTheDocument();

			await userEvent.click(screen.getByRole("link", { name: "Dashboard" }));

			expect(screen.queryByRole("button", { name: "Reload" })).not.toBeInTheDocument();
			expect(await screen.findByRole("heading", { name: "Dashboard home" })).toBeInTheDocument();
		});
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
