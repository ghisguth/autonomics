import { fireEvent, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useLocation } from "react-router";
import { renderWithProviders } from "../test/renderWithProviders";
import { RangePanelView, RangeSheet } from "./RangeSheet";

function Location() {
	const { pathname, search } = useLocation();
	return <output aria-label="location">{`${pathname}${search}`}</output>;
}

function renderSheet(url: string) {
	return renderWithProviders(
		<>
			<RangeSheet />
			<Location />
		</>,
		url,
	);
}

const trigger = (name: RegExp) => screen.getByRole("button", { name });

describe("RangeSheet", () => {
	beforeEach(() => vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-09T20:00:00Z") }));
	afterEach(() => vi.useRealTimers());

	it("labels the button with the preset", () => {
		renderSheet("/runs?range=30d");

		expect(trigger(/^Change date range/)).toHaveAccessibleName("Change date range, Last 30 days");
		expect(trigger(/^Change date range/)).toHaveTextContent("Last 30 days");
		expect(trigger(/^Change date range/)).toHaveClass("h-11");
	});

	it("labels the button with the days of a custom range", () => {
		renderSheet("/runs?from=2026-09-12&to=2026-12-09");

		expect(trigger(/^Change date range/)).toHaveTextContent("Sep 12 – Dec 9");
		expect(trigger(/^Change date range/)).toHaveAccessibleName("Change date range, Sep 12 – Dec 9");
	});

	it("opens a sheet with the presets, the current one pressed, and From and To", async () => {
		renderSheet("/runs?range=30d");

		await userEvent.click(trigger(/^Change date range/));

		expect(screen.getByRole("dialog", { name: "Date range" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Last 30 days" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("button", { name: "Last 90 days" })).toHaveAttribute("aria-pressed", "false");
		expect(screen.getAllByRole("button", { name: /^Last \d+ days$/ })).toHaveLength(5);
		expect(screen.getByLabelText("From")).toHaveValue("2026-11-10");
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-09");
		expect(screen.getByLabelText("From")).toHaveClass("text-base");
		expect(screen.getByRole("button", { name: "Done" })).toBeInTheDocument();
	});

	it("has 44 px Previous and Next buttons that shift the window, Next disabled on today", async () => {
		renderSheet("/runs?range=30d");

		expect(trigger(/^Next period$/)).toBeDisabled();
		expect(trigger(/^Previous period$/)).toHaveClass("h-11", "w-11");
		await userEvent.click(trigger(/^Previous period$/));

		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?from=2026-10-11&to=2026-11-09");
		expect(trigger(/^Next period$/)).toBeEnabled();
		await userEvent.click(trigger(/^Next period$/));
		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?range=30d");
	});

	it("draws the focus ring on keyboard focus only on the trigger", () => {
		renderSheet("/runs?range=30d");

		expect(trigger(/^Change date range/)).toHaveClass("outline-none", "focus-visible:outline-2", "focus-visible:outline-brand");
	});

	it("pushes a tapped preset into the URL and closes", async () => {
		renderSheet("/runs?range=90d&tab=a");
		await userEvent.click(trigger(/^Change date range/));

		await userEvent.click(screen.getByRole("button", { name: "Last 30 days" }));

		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?range=30d&tab=a");
		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
	});

	it("applies a date as it changes, keeps the sheet open and clamps To to From", async () => {
		renderSheet("/runs?from=2026-08-14&to=2026-11-18");
		await userEvent.click(trigger(/^Change date range/));

		// user-event cannot type into a controlled date input in jsdom; the change event is what the browser fires.
		fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-12-01" } });

		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?from=2026-12-01&to=2026-12-01");
		expect(screen.getByRole("dialog")).toBeInTheDocument();
		expect(screen.getByLabelText("To")).toHaveValue("2026-12-01");
	});

	it("clamps From to To when To moves before it", async () => {
		renderSheet("/runs?from=2026-08-14&to=2026-11-18");
		await userEvent.click(trigger(/^Change date range/));

		fireEvent.change(screen.getByLabelText("To"), { target: { value: "2026-07-01" } });

		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?from=2026-07-01&to=2026-07-01");
	});

	it("keeps a typed year as a draft in the sheet", async () => {
		renderSheet("/runs?from=2026-08-14&to=2026-11-18");
		await userEvent.click(trigger(/^Change date range/));

		fireEvent.change(screen.getByLabelText("From"), { target: { value: "0202-08-14" } });
		expect(screen.getByLabelText("location").textContent).toBe("/runs?from=2026-08-14&to=2026-11-18");
		expect(screen.getByRole("dialog")).toBeInTheDocument();
		expect(screen.getByLabelText("From")).toHaveValue("0202-08-14");
		fireEvent.change(screen.getByLabelText("From"), { target: { value: "2025-08-14" } });
		expect(screen.getByLabelText("location").textContent).toBe("/runs?from=2025-08-14&to=2026-11-18");
	});

	it("closes with Done and with Escape", async () => {
		renderSheet("/runs?range=30d");
		await userEvent.click(trigger(/^Change date range/));
		await userEvent.click(screen.getByRole("button", { name: "Done" }));
		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();

		await userEvent.click(trigger(/^Change date range/));
		await userEvent.keyboard("{Escape}");

		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
		expect(screen.getByLabelText("location")).toHaveTextContent("/runs?range=30d");
	});
});

describe("RangePanelView", () => {
	it("renders from props alone and marks no preset for a custom range", () => {
		renderWithProviders(<RangePanelView range={{ from: "2026-09-12", to: "2026-12-09", preset: null }} today="2026-12-09" onPreset={vi.fn()} onDates={vi.fn()} />);

		expect(screen.queryAllByRole("button", { pressed: true })).toHaveLength(0);
		expect(screen.getByLabelText("To")).toHaveAttribute("max", "2026-12-09");
	});
});
