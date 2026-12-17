import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ChartTooltip } from "./ChartTooltip";

const row = { day: 20_310, date: "2026-08-10", km: 12.34 };
const payload = [{ dataKey: "km", name: "Distance", value: 12.34, color: "var(--chart-1)", payload: row }] as never;

describe("ChartTooltip", () => {
	it("shows the exact local date and the value with its unit", () => {
		render(<ChartTooltip active payload={payload} unit="km" />);

		expect(screen.getByText("Mon, Aug 10")).toBeInTheDocument();
		expect(screen.getByText("Distance: 12.3 km")).toBeInTheDocument();
	});

	it("reads the date from the row, not from the axis label", () => {
		render(<ChartTooltip active payload={payload} label={20_310} unit="km" />);

		expect(screen.getByText("Mon, Aug 10")).toBeInTheDocument();
	});

	it("names a partial point under the date", () => {
		const partial = [{ dataKey: "km", name: "Distance", value: 14.3, payload: { ...row, partial: "clipped Aug 14–16 · 3d" } }] as never;
		render(<ChartTooltip active payload={partial} unit="km" />);

		expect(screen.getByText("Mon, Aug 10")).toBeInTheDocument();
		expect(screen.getByText("clipped Aug 14–16 · 3d")).toBeInTheDocument();
	});

	it("shows nothing on an inserted gap row", () => {
		const gap = [{ dataKey: "km", name: "Distance", value: null, payload: { day: 20_311, date: "2026-08-11", gap: true, km: null } }] as never;
		const { container } = render(<ChartTooltip active payload={gap} unit="km" />);

		expect(container).toBeEmptyDOMElement();
	});

	it("shows nothing when inactive", () => {
		const { container } = render(<ChartTooltip active={false} payload={payload} unit="km" />);

		expect(container).toBeEmptyDOMElement();
	});

	it("reads a range value as lo\u2013hi with the unit", () => {
		const range = [{ dataKey: "band", name: "Balanced range", value: [52, 60.4], color: "var(--surface-muted)", payload: { ...row, band: [52, 60.4] } }] as never;
		render(<ChartTooltip active payload={range} unit="ms" />);

		expect(screen.getByText("Balanced range: 52\u201360 ms")).toBeInTheDocument();
		// Recharts hands a stroke-less area its fill (a near-surface colour) as the entry colour: the line must stay readable.
		expect(screen.getByText("Balanced range: 52\u201360 ms").style.color).toBe("var(--text-secondary)");
	});

	it("appends the status label only to the series that has one, never to the average beside it", () => {
		const status = { hrv: { tone: "good", label: "Balanced" } };
		const both = [
			{ dataKey: "hrv", name: "Overnight HRV", value: 55, payload: { ...row, hrv: 55, avg: 53, status } },
			{ dataKey: "avg", name: "7-day average", value: 53, payload: { ...row, hrv: 55, avg: 53, status } },
		] as never;
		render(<ChartTooltip active payload={both} unit="ms" />);

		expect(screen.getByText("Overnight HRV: 55 ms \u00b7 Balanced")).toBeInTheDocument();
		expect(screen.getByText("7-day average: 53 ms")).toBeInTheDocument();
	});

	it.each([
		["bpm", 61.4, "61 bpm"],
		["mmHg", 118.6, "119 mmHg"],
		["brpm", 14.26, "14.3 brpm"],
		["widgets", 3.14, "3.1 widgets"],
	])("formats %s with its own decimals", (unit, value, text) => {
		const one = [{ dataKey: "v", name: "Value", value, payload: { ...row, v: value } }] as never;
		render(<ChartTooltip active payload={one} unit={unit} />);

		expect(screen.getByText(`Value: ${text}`)).toBeInTheDocument();
	});

	it("lists the day's tags as a Tags line when the row's day has a marker, matched by date and not by index", () => {
		render(
			<ChartTooltip
				active
				payload={payload}
				unit="km"
				markers={[
					{ date: "2026-09-01", label: "Race" },
					{ date: "2026-08-10", label: "Illness, Fast" },
				]}
			/>,
		);

		expect(screen.getByText("Tags: Illness, Fast")).toBeInTheDocument();
	});

	// passes-at-base: an untagged day shows no Tags line, and a marker on another day stays out of this day's card
	it("shows no Tags line on a day without a marker", () => {
		render(<ChartTooltip active payload={payload} unit="km" markers={[{ date: "2026-08-11", label: "Race" }]} />);

		expect(screen.queryByText(/^Tags:/)).not.toBeInTheDocument();
	});
});
