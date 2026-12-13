import { act, fireEvent, renderHook, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { TEST_TIME_ZONE } from "../test/timeZone";
import { TimeZoneContext } from "./timeZone";
import { MemoryRouter, useLocation } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { RangePicker } from "./RangePicker";
import { useDateRange } from "./useDateRange";

function Location() {
	const { pathname, search } = useLocation();
	return <output aria-label="location">{`${pathname}${search}`}</output>;
}

function renderPicker(url: string) {
	return renderWithProviders(
		<>
			<RangePicker />
			<Location />
		</>,
		url,
	);
}

function setVisibility(state: DocumentVisibilityState) {
	Object.defineProperty(document, "visibilityState", { configurable: true, get: () => state });
}

describe("RangePicker and useDateRange", () => {
	beforeEach(() => vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-09T20:00:00Z") }));
	afterEach(() => vi.useRealTimers());
	afterEach(() => Reflect.deleteProperty(document, "visibilityState"));

	it("shows the preset from the URL", () => {
		renderPicker("/runs?range=30d");

		expect(screen.getByRole("combobox", { name: "Date range" })).toHaveDisplayValue("Last 30 days");
		expect(screen.getByLabelText("From")).toHaveValue("2026-11-10");
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-09");
		expect(screen.getByLabelText("From")).toHaveAttribute("max", "2026-12-09");
		expect(screen.getByLabelText("To")).toHaveAttribute("max", "2026-12-09");
	});

	it("is hidden below sm (the sheet replaces it) and one row from sm up", () => {
		renderPicker("/runs?range=30d");

		const group = screen.getByRole("group", { name: "Range" });
		expect(group).toHaveClass("hidden", "sm:flex", "sm:w-auto", "sm:flex-nowrap");
		for (const control of [screen.getByRole("combobox", { name: "Date range" }), screen.getByLabelText("From"), screen.getByLabelText("To")]) {
			expect(control).toHaveClass("h-11", "sm:h-9");
		}
	});

	it("steps back by the window and forward again to the preset", async () => {
		renderPicker("/runs?range=30d&tab=a");

		await userEvent.click(screen.getByRole("button", { name: "Previous period" }));
		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?tab=a&from=2026-10-11&to=2026-11-09");

		await userEvent.click(screen.getByRole("button", { name: "Next period" }));
		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?tab=a&range=30d");
	});

	it("disables Next on a range that ends today", () => {
		renderPicker("/runs?range=30d");

		expect(screen.getByRole("button", { name: "Next period" })).toBeDisabled();
		expect(screen.getByRole("button", { name: "Previous period" })).toBeEnabled();
	});

	it("draws the focus ring on keyboard focus only, for the select, the dates and the steppers", () => {
		renderPicker("/runs?range=30d");

		for (const control of [screen.getByRole("combobox", { name: "Date range" }), screen.getByLabelText("From"), screen.getByRole("button", { name: "Previous period" })]) {
			expect(control).toHaveClass("outline-none", "focus-visible:outline-2", "focus-visible:outline-brand");
		}
	});

	it("pushes a preset into the URL", async () => {
		renderPicker("/runs?range=30d&tab=a");

		await userEvent.selectOptions(screen.getByRole("combobox", { name: "Date range" }), "Last 180 days");

		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?range=180d&tab=a");
	});

	it("pushes custom dates into the URL and shows Custom range", () => {
		renderPicker("/runs");

		// user-event cannot type into a controlled date input in jsdom; the change event is what the browser fires.
		fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-08-14" } });

		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?from=2026-08-14&to=2026-12-09");
		expect(screen.getByRole("combobox", { name: "Date range" })).toHaveDisplayValue("Custom range");
	});

	it("keeps from on or before to", () => {
		renderPicker("/runs?from=2026-08-14&to=2026-11-18");

		fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-07-01" } });

		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?from=2026-07-01&to=2026-07-01");
	});

	it("keeps a typed year as a draft and applies it once it is a whole day", () => {
		renderPicker("/runs?from=2026-08-14&to=2026-11-18");

		for (const typed of ["0002-08-14", "0020-08-14", "0202-08-14"]) {
			fireEvent.change(screen.getByLabelText("From"), { target: { value: typed } });
			expect(screen.getByLabelText("location").textContent).toBe("/runs?from=2026-08-14&to=2026-11-18");
			expect(screen.getByLabelText("From")).toHaveValue(typed);
		}

		expect(screen.getByRole("combobox", { name: "Date range" })).toHaveDisplayValue("Custom range");
		fireEvent.change(screen.getByLabelText("From"), { target: { value: "2025-08-14" } });
		expect(screen.getByLabelText("location").textContent).toBe("/runs?from=2025-08-14&to=2026-11-18");
	});

	it("drops an unfinished date on blur and leaves the URL alone", () => {
		renderPicker("/runs?from=2026-08-14&to=2026-11-18");

		fireEvent.change(screen.getByLabelText("To"), { target: { value: "0202-11-18" } });
		expect(screen.getByLabelText("location").textContent).toBe("/runs?from=2026-08-14&to=2026-11-18");
		expect(screen.getByLabelText("To")).toHaveValue("0202-11-18");
		fireEvent.blur(screen.getByLabelText("To"));
		expect(screen.getByLabelText("To")).toHaveValue("2026-11-18");
	});

	it("keeps a day after today as a draft", () => {
		renderPicker("/runs?from=2026-08-14&to=2026-11-18");

		fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-12-31" } });
		expect(screen.getByLabelText("location").textContent).toBe("/runs?from=2026-08-14&to=2026-11-18");
	});

	it("moves To along so a far From stays within the API's limit", () => {
		renderPicker("/runs?from=2026-08-14&to=2026-11-18");

		fireEvent.change(screen.getByLabelText("From"), { target: { value: "2010-01-01" } });
		expect(screen.getByLabelText("location").textContent).toBe("/runs?from=2010-01-01&to=2020-01-08");
		expect(screen.getByRole("combobox", { name: "Date range" })).toHaveDisplayValue("Custom range");
	});

	it("sets min 2000-01-01 on both dates", () => {
		renderPicker("/runs?range=30d");

		expect(screen.getByLabelText("From")).toHaveAttribute("min", "2000-01-01");
		expect(screen.getByLabelText("To")).toHaveAttribute("min", "2000-01-01");
	});

	it("rolls today over when the tab becomes visible after midnight", () => {
		vi.setSystemTime(new Date("2026-12-10T07:30:00Z"));
		renderPicker("/runs?range=30d");
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-09");

		vi.setSystemTime(new Date("2026-12-10T08:30:00Z"));
		setVisibility("visible");
		act(() => {
			document.dispatchEvent(new Event("visibilitychange"));
		});
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-10");
		expect(screen.getByLabelText("To")).toHaveAttribute("max", "2026-12-10");
		expect(screen.getByLabelText("From")).toHaveValue("2026-11-11");
	});

	it("rolls today over on window focus", () => {
		vi.setSystemTime(new Date("2026-12-10T07:30:00Z"));
		renderPicker("/runs?range=30d");
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-09");

		vi.setSystemTime(new Date("2026-12-10T08:30:00Z"));
		act(() => {
			window.dispatchEvent(new Event("focus"));
		});
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-10");
	});

	// passes-at-base: locks the visible-only refresh
	it("does not re-read the day while the tab is hidden", () => {
		vi.setSystemTime(new Date("2026-12-10T07:30:00Z"));
		renderPicker("/runs?range=30d");
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-09");

		vi.setSystemTime(new Date("2026-12-10T08:30:00Z"));
		setVisibility("hidden");
		act(() => {
			document.dispatchEvent(new Event("visibilitychange"));
		});
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-09");
	});

	it("rolls today over within a minute in a tab that stays visible", () => {
		vi.useRealTimers();
		vi.useFakeTimers({ toFake: ["Date", "setInterval", "clearInterval"], now: new Date("2026-12-10T07:59:30Z") });
		renderPicker("/runs?range=30d");
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-09");

		act(() => {
			vi.advanceTimersByTime(60_000);
		});
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-10");
	});

	it("returns from, to and preset for the API", () => {
		const wrapper = ({ children }: { children: ReactNode }) => (
			<TimeZoneContext.Provider value={TEST_TIME_ZONE}>
				<MemoryRouter initialEntries={["/runs?range=30d"]}>{children}</MemoryRouter>
			</TimeZoneContext.Provider>
		);

		const { result } = renderHook(() => useDateRange(), { wrapper });

		expect(result.current).toEqual({ from: "2026-11-10", to: "2026-12-09", preset: 30 });
	});
});
