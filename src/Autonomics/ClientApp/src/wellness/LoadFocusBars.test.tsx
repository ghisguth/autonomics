import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { loadFocus } from "../dashboard/snapshot";
import { LoadFocusBars } from "./LoadFocusBars";
import { emptyDay } from "./testFixtures";

const day = {
	...emptyDay("2026-11-11"),
	loadBalanceFeedback: "AEROBIC_LOW_FOCUS",
	loadAerobicLow: 412,
	loadAerobicLowTargetMin: 300,
	loadAerobicLowTargetMax: 600,
	loadAerobicHigh: 700,
	loadAerobicHighTargetMin: 400,
	loadAerobicHighTargetMax: 650,
	loadAnaerobic: 20,
	loadAnaerobicTargetMin: 10,
	loadAnaerobicTargetMax: 50,
};

describe("LoadFocusBars", () => {
	it("writes each value and its target as the label of the row", () => {
		render(<LoadFocusBars days={[day]} />);

		expect(screen.getByRole("img", { name: "Low aerobic 412, target 300 to 600" })).toBeInTheDocument();
		expect(screen.getByRole("img", { name: "High aerobic 700, target 400 to 650" })).toBeInTheDocument();
		expect(screen.getByRole("img", { name: "Anaerobic 20, target 10 to 50" })).toBeInTheDocument();
	});

	it("fills each row in its category colour, on a scale of 1.1 times the largest number", () => {
		render(<LoadFocusBars days={[day]} />);

		const fill = (name: string) => screen.getByRole("img", { name }).querySelector("[data-fill]") as HTMLElement;
		expect(fill("Low aerobic 412, target 300 to 600")).toHaveClass("bg-chart-2");
		expect(fill("High aerobic 700, target 400 to 650")).toHaveClass("bg-chart-3");
		expect(fill("Anaerobic 20, target 10 to 50")).toHaveClass("bg-chart-4");
		expect(Number.parseFloat(fill("High aerobic 700, target 400 to 650").style.width)).toBeCloseTo((700 / (1.1 * 700)) * 100, 3);
		expect(Number.parseFloat(fill("Low aerobic 412, target 300 to 600").style.width)).toBeCloseTo((412 / 770) * 100, 3);
	});

	it("marks the target as a dashed outline", () => {
		render(<LoadFocusBars days={[day]} />);

		const target = screen.getByRole("img", { name: "Low aerobic 412, target 300 to 600" }).querySelector("[data-target]") as HTMLElement;
		expect(target).toHaveClass("border-dashed");
		expect(Number.parseFloat(target.style.left)).toBeCloseTo((300 / 770) * 100, 3);
		expect(Number.parseFloat(target.style.width)).toBeCloseTo((300 / 770) * 100, 3);
	});

	it("reads the latest day that has a load focus and draws nothing without a value", () => {
		const newer = { ...day, date: "2026-11-12", loadAerobicLow: 100 };
		const { container, rerender } = render(<LoadFocusBars days={[day, newer, emptyDay("2026-11-13")]} />);
		expect(screen.getByRole("img", { name: "Low aerobic 100, target 300 to 600" })).toBeInTheDocument();

		rerender(<LoadFocusBars days={[{ ...day, loadAnaerobic: null }]} />);
		expect(container).toBeEmptyDOMElement();
		rerender(<LoadFocusBars days={[{ ...day, loadAerobicHighTargetMax: null }]} />);
		expect(container).toBeEmptyDOMElement();
		rerender(<LoadFocusBars days={[emptyDay("2026-11-10")]} />);
		expect(container).toBeEmptyDOMElement();
	});

	it("scales to a target max that is larger than every value", () => {
		const wide = { ...day, loadAerobicLowTargetMax: 2000, loadAerobicLow: 100 };
		render(<LoadFocusBars days={[wide]} />);

		const fill = screen.getByRole("img", { name: "Low aerobic 100, target 300 to 2000" }).querySelector("[data-fill]") as HTMLElement;
		expect(Number.parseFloat(fill.style.width)).toBeCloseTo((100 / 2200) * 100, 3);
	});

	it("stacks each label above a full-width track capped at sm:max-w-sm and right-aligned tabular value without sm:w-72", () => {
		const { container } = render(<LoadFocusBars days={[day]} />);

		const root = container.firstElementChild as HTMLElement;
		expect(root).toHaveClass("w-full", "sm:max-w-sm");
		expect(root).not.toHaveClass("sm:w-72");

		const rows = screen.getAllByRole("img");
		expect(rows).toHaveLength(3);
		for (const row of rows) {
			expect(row).toHaveClass("flex-col");
			const [label, barLine] = Array.from(row.children) as [HTMLElement, HTMLElement];
			expect(label.tagName).toBe("SPAN");
			expect(label).not.toHaveClass("w-20");
			expect(barLine).toHaveClass("flex");
			expect(barLine.children).toHaveLength(2);
			const [track, value] = Array.from(barLine.children) as [HTMLElement, HTMLElement];
			expect(track).toHaveAttribute("data-track");
			expect(track).toHaveClass("flex-1", "min-w-0");
			expect(value).toHaveClass("tabular-nums", "text-right");
		}

		expect(screen.getByText("Optimal range")).toBeInTheDocument();
	});

	it("renders identical fill and target percentages to the dashboard loadFocus bars for the same day", () => {
		const focus = loadFocus([day]);
		expect(focus).not.toBeNull();
		render(<LoadFocusBars days={[day]} />);

		for (const bar of focus!.bars) {
			expect(bar.target).not.toBeNull();
			const row = screen.getByRole("img", { name: `${bar.label} ${bar.value}, target ${bar.target!.min} to ${bar.target!.max}` });
			const fill = row.querySelector("[data-fill]") as HTMLElement;
			const target = row.querySelector("[data-target]") as HTMLElement;
			expect((bar.value / bar.scale) * 100).toBeCloseTo(Number.parseFloat(fill.style.width), 3);
			expect((bar.target!.min / bar.scale) * 100).toBeCloseTo(Number.parseFloat(target.style.left), 3);
			expect(((bar.target!.max - bar.target!.min) / bar.scale) * 100).toBeCloseTo(Number.parseFloat(target.style.width), 3);
		}
	});
});
