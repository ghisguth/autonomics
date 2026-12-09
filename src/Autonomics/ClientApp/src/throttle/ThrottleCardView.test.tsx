import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ThrottleCardView } from "./ThrottleCardView";
import { greenDay, redDay, throttleSettings, unknownDay } from "./testFixtures";

function section(name: string): HTMLElement {
	return screen.getByRole("group", { name });
}

describe("ThrottleCardView", () => {
	it("shows a green day with its directive, date and per-signal numbers", () => {
		render(<ThrottleCardView day={greenDay} settings={throttleSettings} />);

		expect(screen.getByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
		expect(screen.getByText("Directive for a green day, as the API words it.")).toBeInTheDocument();
		expect(screen.getByText("Thu, Oct 15")).toBeInTheDocument();
		expect(screen.getByTestId("condition")).toHaveClass("bg-good-subtle");

		const hrv = section("HRV");
		expect(within(hrv).getByText("7-day average vs 60-day baseline")).toBeInTheDocument();
		expect(within(hrv).getByText("Clear")).toHaveClass("text-good");
		expect(within(hrv).getByText("52.3 ms")).toBeInTheDocument();
		expect(within(hrv).getByText("Threshold").nextElementSibling).toHaveTextContent("44.6 ms");
		expect(within(hrv).getByText("Baseline").nextElementSibling).toHaveTextContent("50.1 ms from 58 days");
		expect(within(hrv).getByText("LOW, UNBALANCED or POOR").nextElementSibling).toHaveTextContent("1 of 5 days");

		const sleep = section("Sleep");
		expect(within(sleep).getByText("3-day average vs 60-day baseline")).toBeInTheDocument();
		expect(within(sleep).getByText("Floor").nextElementSibling).toHaveTextContent("70.2");

		const readiness = section("Readiness");
		expect(within(readiness).getByText("Previous 3-day average").nextElementSibling).toHaveTextContent("62.2");
		expect(within(readiness).getByText("Floor").nextElementSibling).toHaveTextContent("48.8");
	});

	it("shows a red day with only HRV fired", () => {
		render(<ThrottleCardView day={redDay} settings={throttleSettings} />);

		expect(screen.getByRole("heading", { name: "Condition Red" })).toBeInTheDocument();
		expect(screen.getByTestId("condition")).toHaveClass("bg-bad-subtle");
		expect(screen.getByText("Directive for a red day, as the API words it.")).toBeInTheDocument();
		expect(within(section("HRV")).getByText("Fired")).toHaveClass("text-bad");
		expect(within(section("HRV")).getByText("LOW, UNBALANCED or POOR").nextElementSibling).toHaveTextContent("4 of 5 days");
		expect(within(section("Sleep")).getByText("Clear")).toHaveClass("text-good");
		expect(within(section("Readiness")).getByText("Clear")).toHaveClass("text-good");
		expect(screen.getAllByText("Fired")).toHaveLength(1);
	});

	it("shows an unknown day with dashes that say why", () => {
		render(<ThrottleCardView day={unknownDay} settings={throttleSettings} />);

		expect(screen.getByRole("heading", { name: "Condition Unknown" })).toBeInTheDocument();
		expect(screen.getByTestId("condition")).toHaveClass("bg-surface-muted");
		expect(screen.getByText("Not enough signals have data for a verdict (at least 2 needed)")).toBeInTheDocument();
		expect(screen.getAllByText("No data")).toHaveLength(3);
		expect(screen.getAllByText("No data")[0]).toHaveClass("text-muted");

		const hrv = section("HRV");
		const dashes = within(hrv).getAllByText("—");
		expect(dashes.length).toBeGreaterThanOrEqual(4);
		for (const dash of dashes) {
			expect(dash).toHaveAttribute("title");
			expect(dash.getAttribute("title")).not.toBe("");
		}
		expect(within(hrv).getByText("LOW, UNBALANCED or POOR").nextElementSibling).toHaveTextContent("— of 5 days");
	});

	it("names no numbers without settings", () => {
		render(<ThrottleCardView day={unknownDay} settings={null} />);

		expect(screen.getByText("Not enough signals have data for a verdict")).toBeInTheDocument();
		expect(within(section("HRV")).getByText("average vs baseline")).toBeInTheDocument();
		expect(within(section("HRV")).getByText("LOW, UNBALANCED or POOR").nextElementSibling).toHaveTextContent("—");
		expect(within(section("Readiness")).getByText("Previous average")).toBeInTheDocument();
	});

	it("draws a fired verdict from the API even when the value is above its threshold", () => {
		const day = { ...redDay, sleep: { ...redDay.sleep, verdict: "fired" as const, value: 90, threshold: 70 } };

		render(<ThrottleCardView day={day} settings={throttleSettings} />);

		expect(within(section("Sleep")).getByText("Fired")).toHaveClass("text-bad");
	});
});
