import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { ChartTooltip } from "./ChartTooltip";

const payload = [{ dataKey: "km", name: "Distance", value: 12.34, color: "var(--chart-1)" }] as never;

describe("ChartTooltip", () => {
	it("shows the exact local date and the value with its unit", () => {
		render(<ChartTooltip active payload={payload} label="2026-08-10" unit="km" />);

		expect(screen.getByText("Mon, Aug 10")).toBeInTheDocument();
		expect(screen.getByText("Distance: 12.3 km")).toBeInTheDocument();
	});

	it("shows nothing when inactive", () => {
		const { container } = render(<ChartTooltip active={false} payload={payload} label="2026-08-10" unit="km" />);

		expect(container).toBeEmptyDOMElement();
	});
});
