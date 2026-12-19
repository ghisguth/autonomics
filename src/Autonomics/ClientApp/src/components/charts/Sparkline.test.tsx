import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { Sparkline } from "./Sparkline";
import { sparklineGeometry, type SparklinePoint } from "./sparklineGeometry";

const window = { from: "2026-11-01", to: "2026-11-10" };

function point(date: string, value: number | null, extra: Partial<SparklinePoint> = {}): SparklinePoint {
	return { date, value, ...extra };
}

describe("sparklineGeometry", () => {
	it("places a day at the centre of its slot of the window and draws a missing day as a gap", () => {
		const geometry = sparklineGeometry(window, [point("2026-11-01", 10), point("2026-11-02", 20), point("2026-11-05", 20), point("2026-11-06", 10)], []);

		// 10 days over a width of 100: a slot is 10 wide, day 1 is centred at 5.
		expect(geometry.path).toBe("M5 36.67 L15 3.33 M45 3.33 L55 36.67");
		expect(geometry.domain).toEqual([9, 21]);
	});

	it("draws a lone day as a dot, not as nothing", () => {
		const geometry = sparklineGeometry(window, [point("2026-11-03", 12)], []);

		expect(geometry.path).toBe("M25 20 L25 20");
	});

	it("keeps the domain over the low and high of a range, not only the values", () => {
		const withRange = sparklineGeometry(window, [point("2026-11-01", 10, { low: 0, high: 30 }), point("2026-11-02", 12, { low: 0, high: 30 })], []);
		const without = sparklineGeometry(window, [point("2026-11-01", 10), point("2026-11-02", 12)], []);

		expect(withRange.domain).toEqual([-3, 33]);
		expect(without.domain).toEqual([9.8, 12.2]);
		expect(withRange.ranges).toEqual(["M5 36.67 L15 36.67 L15 3.33 L5 3.33 Z"]);
	});

	it("draws a range only over days that have both ends, one polygon per run, and a lone day as one slot", () => {
		const geometry = sparklineGeometry(window, [point("2026-11-01", 10, { low: 5, high: 15 }), point("2026-11-02", 10, { low: 5, high: 15 }), point("2026-11-03", 10, { low: 5 }), point("2026-11-04", 10, { low: 5, high: 15 })], []);

		expect(geometry.ranges).toHaveLength(2);
		expect(geometry.ranges[1]).toBe("M30 36.67 L40 36.67 L40 3.33 L30 3.33 Z");
	});

	it("clips a band to the window and keeps its tone", () => {
		const geometry = sparklineGeometry(
			window,
			[point("2026-11-02", 1)],
			[
				{ from: "2026-10-20", to: "2026-11-03", tone: "good", label: "Improvement" },
				{ from: "2026-11-09", to: "2026-11-30", tone: "bad", label: "Decline" },
				{ from: "2026-12-01", to: "2026-12-05", tone: "neutral", label: "Plateau" },
			],
		);

		expect(geometry.bands).toEqual([
			{ x: 0, width: 30, tone: "good" },
			{ x: 80, width: 20, tone: "bad" },
		]);
	});

	it("draws nothing without a value in the window", () => {
		expect(sparklineGeometry(window, [], [])).toEqual({ path: "", ranges: [], bands: [], domain: null });
		expect(sparklineGeometry(window, [point("2026-11-02", null), point("2026-10-01", 5)], []).path).toBe("");
	});
});

describe("Sparkline", () => {
	it("is a hidden SVG that stretches over its width with a stroke that does not scale", () => {
		const { container } = render(<Sparkline {...window} points={[point("2026-11-01", 10), point("2026-11-02", 20)]} bands={[{ from: "2026-11-01", to: "2026-11-02", tone: "good", label: "x" }]} />);

		const svg = container.querySelector("svg");
		expect(svg).toHaveAttribute("aria-hidden", "true");
		expect(svg).toHaveAttribute("preserveAspectRatio", "none");
		expect(container.querySelector("path[data-line]")).toHaveAttribute("vector-effect", "non-scaling-stroke");
		expect(container.querySelector("path[data-line]")).toHaveAttribute("stroke", "var(--chart-1)");
		expect(container.querySelector("rect[data-band]")).toHaveAttribute("fill", "var(--chart-band-positive)");
	});

	it("renders nothing for an empty input", () => {
		const { container } = render(<Sparkline {...window} points={[]} />);

		expect(container).toBeEmptyDOMElement();
	});

	it("uses h-10 by default and applies a caller height class", () => {
		const { container, rerender } = render(<Sparkline {...window} points={[point("2026-11-01", 10), point("2026-11-02", 20)]} />);
		expect(container.querySelector("svg")).toHaveClass("h-10", "w-full");

		rerender(<Sparkline {...window} points={[point("2026-11-01", 10), point("2026-11-02", 20)]} height="h-14" />);
		expect(container.querySelector("svg")).toHaveClass("h-14", "w-full");
		expect(container.querySelector("svg")).not.toHaveClass("h-10");
	});
});
