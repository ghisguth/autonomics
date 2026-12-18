import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ThrottleCardView } from "./ThrottleCardView";
import { greenDay, hrvFalling, redDay, shortSleep, throttleSettings, unknownDay } from "./testFixtures";

function gate(name: string): HTMLElement {
	return screen.getByRole("group", { name });
}

describe("ThrottleCardView", () => {
	it("shows a green day with its directive, date and the five gates in one strip", () => {
		render(<ThrottleCardView day={greenDay} settings={throttleSettings} />);

		expect(screen.getByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
		expect(screen.getByText("Directive for a green day, as the API words it.")).toBeInTheDocument();
		expect(screen.getByText("Thu, Oct 15")).toBeInTheDocument();
		expect(screen.getByTestId("condition")).toHaveClass("bg-good-subtle");

		const strip = screen.getByTestId("gate-strip");
		expect(strip).toHaveClass("grid-cols-2", "sm:grid-cols-3", "lg:grid-cols-5");
		expect(screen.getByRole("region", { name: "Readiness Throttle" })).toContainElement(strip);
		expect(
			within(strip)
				.getAllByRole("group")
				.map((group) => group.getAttribute("aria-label")),
		).toEqual(["HRV", "Sleep", "Readiness", "Short sleep", "HRV falling"]);
	});

	it("shows a subtle week-type badge only when the day sits in a training block", () => {
		const { rerender } = render(<ThrottleCardView day={greenDay} settings={throttleSettings} />);
		expect(screen.queryByTestId("week-type")).toBeNull();

		rerender(<ThrottleCardView day={{ ...greenDay, trainingCalendar: { blockName: "Spring base", weekNumber: 4, weekType: "deload", retestDate: null, daysUntilRetest: null } }} settings={throttleSettings} />);
		const badge = screen.getByTestId("week-type");
		expect(badge).toHaveTextContent("Week 4 · Deload");
		expect(badge).toHaveClass("text-xs", "bg-surface-muted");
		expect(screen.getByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
	});

	it("says when the overnight data is older than the judged day, and stays quiet when it is not", () => {
		const stale = { ...greenDay, latestOvernightDate: "2026-10-14" };

		const { rerender } = render(<ThrottleCardView day={stale} settings={throttleSettings} />);

		const line = screen.getByTestId("overnight-stale");
		expect(line).toHaveTextContent("Overnight data through Wed, Oct 14");
		expect(line).toHaveClass("text-caution");
		expect(screen.getByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
		expect(screen.getByText("Directive for a green day, as the API words it.")).toBeInTheDocument();

		rerender(<ThrottleCardView day={greenDay} settings={throttleSettings} />);
		expect(screen.queryByTestId("overnight-stale")).toBeNull();
	});

	it("leads each gate with its hero value, then its margin and meta line", () => {
		render(<ThrottleCardView day={greenDay} settings={throttleSettings} />);

		const hrv = gate("HRV");
		expect(within(hrv).getByText("Clear")).toHaveClass("text-good");
		expect(within(hrv).getByText("52.3 ms")).toHaveClass("text-2xl", "font-semibold", "tabular-nums");
		expect(within(hrv).getByText("+7.8 vs floor")).toHaveClass("text-good");
		expect(within(hrv).getByText("60d base 50.1 · 1/5 low")).toHaveClass("text-muted", "text-xs");
		expect(hrv).toHaveAttribute("title", "7-day average vs 60-day baseline, from 58 days");

		const sleep = gate("Sleep");
		expect(within(sleep).getByText("81.6")).toHaveClass("text-2xl");
		expect(within(sleep).getByText("+11.4 vs floor")).toHaveClass("text-good");
		expect(within(sleep).getByText("60d base 78.3")).toBeInTheDocument();
		expect(sleep).toHaveAttribute("title", "3-day average vs 60-day baseline, from 60 days");

		const readiness = gate("Readiness");
		expect(within(readiness).getByText("64.5")).toBeInTheDocument();
		expect(within(readiness).getByText("+15.7 vs floor")).toBeInTheDocument();
		expect(within(readiness).getByText("60d base 60.0 · prev 62.2")).toBeInTheDocument();

		const short = gate("Short sleep");
		expect(within(short).getByText("6h 30m")).toHaveClass("text-2xl");
		expect(within(short).getByText("+1h 30m vs 5h")).toHaveClass("text-good");
		expect(within(short).getByText("2/2 nights")).toBeInTheDocument();
		expect(short).toHaveAttribute("title", "shortest of the last 2 nights vs 5h");

		const falling = gate("HRV falling");
		expect(within(falling).getByText("-2.7 ms")).toHaveClass("text-2xl");
		expect(within(falling).getByText("vs -3.4 ms")).toBeInTheDocument();
		expect(within(falling).getByText("last night 50.1 ms · floor 44.6 ms")).toBeInTheDocument();
		expect(falling).toHaveAttribute("title", "7-day HRV average, 5-day change vs the drop limit");
		expect(within(falling).queryByTestId("gate-bar")).not.toBeInTheDocument();

		const text = hrv.textContent!;
		expect(text.indexOf("52.3 ms")).toBeLessThan(text.indexOf("+7.8 vs floor"));
		expect(text.indexOf("+7.8 vs floor")).toBeLessThan(text.indexOf("60d base"));
	});

	it("shows dashes with their reasons on the HRV falling gate when the numbers are missing", () => {
		const day = { ...greenDay, hrv: { ...greenDay.hrv, threshold: null }, hrvFalling: hrvFalling("noData", { lastNightMs: 48.2 }) };

		render(<ThrottleCardView day={day} settings={throttleSettings} />);

		const falling = gate("HRV falling");
		const [hero, floor] = within(falling).getAllByText("—");
		expect(hero.getAttribute("title")).toBe("No 5-day change: the average or its earlier window has no data");
		expect(floor.getAttribute("title")).toBeTruthy();
		expect(within(falling).queryByText(/ vs /)).not.toBeInTheDocument();
		expect(within(falling).getByText("No data")).toBeInTheDocument();
		expect(within(falling).getByText("last night 48.2 ms · floor")).toBeInTheDocument();
	});

	it("draws a thin bar with a fill in the verdict tone and a mark for the floor and the baseline", () => {
		render(<ThrottleCardView day={redDay} settings={throttleSettings} />);

		const hrvBar = within(gate("HRV")).getByTestId("gate-bar");
		expect(hrvBar).toHaveAttribute("aria-hidden", "true");
		expect(hrvBar).toHaveClass("bg-surface-muted", "h-1");
		expect(within(hrvBar).getByTestId("gate-fill")).toHaveClass("bg-bad");
		expect(within(hrvBar).getAllByTestId("gate-mark")).toHaveLength(2);
		expect(within(within(gate("Sleep")).getByTestId("gate-bar")).getByTestId("gate-fill")).toHaveClass("bg-good");
		expect(within(within(gate("Short sleep")).getByTestId("gate-bar")).getAllByTestId("gate-mark")).toHaveLength(1);
	});

	it("shows a red day with only HRV fired, its margin in the red tone", () => {
		render(<ThrottleCardView day={redDay} settings={throttleSettings} />);

		expect(screen.getByRole("heading", { name: "Condition Red" })).toBeInTheDocument();
		expect(screen.getByTestId("condition")).toHaveClass("bg-bad-subtle");
		expect(within(gate("HRV")).getByText("Fired")).toHaveClass("text-bad");
		expect(within(gate("HRV")).getByText("40.0 ms")).toBeInTheDocument();
		expect(within(gate("HRV")).getByText("-4.5 vs floor")).toHaveClass("text-bad");
		expect(within(gate("HRV")).getByText("60d base 50.1 · 4/5 low")).toBeInTheDocument();
		expect(within(gate("Sleep")).getByText("Clear")).toHaveClass("text-good");
		expect(within(gate("Sleep")).getByText("+9.3 vs floor")).toHaveClass("text-good");
		expect(screen.getAllByText("Fired")).toHaveLength(1);
	});

	it("takes the tone from the API verdict even when a fired value is above its threshold", () => {
		const day = { ...redDay, sleep: { ...redDay.sleep, verdict: "fired" as const, value: 90, threshold: 70 } };

		render(<ThrottleCardView day={day} settings={throttleSettings} />);

		expect(within(gate("Sleep")).getByText("Fired")).toHaveClass("text-bad");
		expect(within(gate("Sleep")).getByText("+20.0 vs floor")).toHaveClass("text-bad");
		expect(within(within(gate("Sleep")).getByTestId("gate-bar")).getByTestId("gate-fill")).toHaveClass("bg-bad");
	});

	it("shows the short sleep margin in hours and in minutes", () => {
		const fired = { ...greenDay, shortSleep: shortSleep("clear", { shortestSleepS: 19_860, nightsInWindow: 2 }) };
		const below = { ...greenDay, shortSleep: shortSleep("fired", { shortestSleepS: 15_000, nightsInWindow: 2 }) };

		const { rerender } = render(<ThrottleCardView day={fired} settings={throttleSettings} />);
		expect(within(gate("Short sleep")).getByText("+31m vs 5h")).toBeInTheDocument();

		rerender(<ThrottleCardView day={below} settings={throttleSettings} />);
		expect(within(gate("Short sleep")).getByText("4h 10m")).toBeInTheDocument();
		expect(within(gate("Short sleep")).getByText("-50m vs 5h")).toHaveClass("text-bad");
	});

	it("shows a threshold whose hours do not multiply to whole seconds to the minute", () => {
		const settings = { ...throttleSettings, shortSleepHours: 4.1 };
		const day = { ...greenDay, shortSleep: shortSleep("clear", { shortestSleepS: 16_560, nightsInWindow: 2 }) };

		render(<ThrottleCardView day={day} settings={settings} />);

		const short = gate("Short sleep");
		expect(short).toHaveAttribute("title", "shortest of the last 2 nights vs 4h 6m");
		expect(within(short).getByText("+30m vs 4h 6m")).toBeInTheDocument();
	});

	it("shows an unknown day with dashes that say why, and no margin or bar", () => {
		render(<ThrottleCardView day={unknownDay} settings={throttleSettings} />);

		expect(screen.getByRole("heading", { name: "Condition Unknown" })).toBeInTheDocument();
		expect(screen.getByTestId("condition")).toHaveClass("bg-surface-muted");
		expect(screen.getByText("Not enough signals have data for a verdict (at least 2 needed)")).toBeInTheDocument();
		expect(screen.getAllByText("No data")).toHaveLength(5);
		expect(screen.getAllByText("No data")[0]).toHaveClass("text-muted");
		expect(screen.queryByTestId("gate-bar")).not.toBeInTheDocument();
		expect(screen.queryByText(/ vs /)).not.toBeInTheDocument();

		for (const name of ["HRV", "Sleep", "Readiness", "Short sleep", "HRV falling"]) {
			const dash = within(gate(name)).getAllByText("—")[0];
			expect(dash.getAttribute("title")).toBeTruthy();
		}
		expect(within(gate("Short sleep")).getAllByText("—")[0]).toHaveAttribute("title", "No night in the window has sleep data");
		expect(within(gate("Short sleep")).getByText("0/2 nights")).toBeInTheDocument();
	});

	it("keeps a dash with its reason for an HRV status count that is null", () => {
		const day = { ...greenDay, hrv: { ...greenDay.hrv, lowStatusDays: null } };

		render(<ThrottleCardView day={day} settings={throttleSettings} />);

		const dash = within(gate("HRV")).getByText("—");
		expect(dash).toHaveAttribute("title", "No night in the window has an HRV status");
		expect(gate("HRV")).toHaveTextContent("60d base 50.1 · —/5 low");
	});

	it("rounds the short sleep margin the way the hero value rounds, down to the minute", () => {
		const day = { ...greenDay, shortSleep: shortSleep("clear", { shortestSleepS: 18_040, nightsInWindow: 2 }) };

		render(<ThrottleCardView day={day} settings={throttleSettings} />);

		expect(within(gate("Short sleep")).getByText("5h 00m")).toBeInTheDocument();
		expect(within(gate("Short sleep")).getByText("0m vs 5h")).toBeInTheDocument();
	});

	it("leaves the margin out when the threshold is null, and keeps the bar", () => {
		const day = { ...greenDay, hrv: { ...greenDay.hrv, threshold: null } };

		render(<ThrottleCardView day={day} settings={throttleSettings} />);

		expect(within(gate("HRV")).queryByText(/ vs floor/)).not.toBeInTheDocument();
		expect(within(gate("HRV")).getByTestId("gate-bar")).toBeInTheDocument();
		expect(within(gate("Sleep")).getByText("+11.4 vs floor")).toBeInTheDocument();
	});

	it("words the meta lines and titles without settings", () => {
		render(<ThrottleCardView day={greenDay} settings={null} />);

		expect(screen.getByText("Directive for a green day, as the API words it.")).toBeInTheDocument();
		expect(within(gate("HRV")).getByText("base 50.1")).toBeInTheDocument();
		expect(gate("HRV")).toHaveAttribute("title", "average vs baseline, from 58 days");
		expect(within(gate("Readiness")).getByText("base 60.0 · prev 62.2")).toBeInTheDocument();
		expect(within(gate("Short sleep")).getByText("2 nights")).toBeInTheDocument();
		expect(gate("Short sleep")).toHaveAttribute("title", "shortest night vs threshold");
		expect(within(gate("Short sleep")).queryByText(/ vs 5h/)).not.toBeInTheDocument();
	});

	it("says there are no numbers without settings on an unknown day", () => {
		render(<ThrottleCardView day={unknownDay} settings={null} />);

		expect(screen.getByText("Not enough signals have data for a verdict")).toBeInTheDocument();
		expect(within(gate("Short sleep")).getByText("0 nights")).toBeInTheDocument();
	});

	it("draws no border or rounded box around any gate", () => {
		render(<ThrottleCardView day={greenDay} settings={throttleSettings} />);

		for (const name of ["HRV", "Sleep", "Readiness", "Short sleep", "HRV falling"]) {
			const classes = Array.from(gate(name).classList);
			expect(classes.filter((c) => c === "border" || c.startsWith("border-") || c.startsWith("rounded"))).toEqual([]);
		}
		expect(screen.getByTestId("gate-strip").className).not.toMatch(/\bborder\b/);
	});
});
