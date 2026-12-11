import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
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

		expect(screen.getByRole("img", { name: "Aerobic low 412, target 300 to 600" })).toBeInTheDocument();
		expect(screen.getByRole("img", { name: "Aerobic high 700, target 400 to 650" })).toBeInTheDocument();
		expect(screen.getByRole("img", { name: "Anaerobic 20, target 10 to 50" })).toBeInTheDocument();
	});

	it("fills good inside the target and caution outside it, on a scale of 1.1 times the largest number", () => {
		render(<LoadFocusBars days={[day]} />);

		const fill = (name: string) => screen.getByRole("img", { name }).querySelector("[data-fill]") as HTMLElement;
		expect(fill("Aerobic low 412, target 300 to 600")).toHaveClass("bg-good");
		expect(fill("Aerobic high 700, target 400 to 650")).toHaveClass("bg-caution");
		expect(fill("Anaerobic 20, target 10 to 50")).toHaveClass("bg-good");
		expect(Number.parseFloat(fill("Aerobic high 700, target 400 to 650").style.width)).toBeCloseTo((700 / (1.1 * 700)) * 100, 3);
		expect(Number.parseFloat(fill("Aerobic low 412, target 300 to 600").style.width)).toBeCloseTo((412 / 770) * 100, 3);
	});

	it("marks the target as a dashed outline", () => {
		render(<LoadFocusBars days={[day]} />);

		const target = screen.getByRole("img", { name: "Aerobic low 412, target 300 to 600" }).querySelector("[data-target]") as HTMLElement;
		expect(target).toHaveClass("border-dashed");
		expect(Number.parseFloat(target.style.left)).toBeCloseTo((300 / 770) * 100, 3);
		expect(Number.parseFloat(target.style.width)).toBeCloseTo((300 / 770) * 100, 3);
	});

	it("reads the latest day that has a load focus and draws nothing without a value", () => {
		const newer = { ...day, date: "2026-11-12", loadAerobicLow: 100 };
		const { container, rerender } = render(<LoadFocusBars days={[day, newer, emptyDay("2026-11-13")]} />);
		expect(screen.getByRole("img", { name: "Aerobic low 100, target 300 to 600" })).toBeInTheDocument();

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

		const fill = screen.getByRole("img", { name: "Aerobic low 100, target 300 to 2000" }).querySelector("[data-fill]") as HTMLElement;
		expect(Number.parseFloat(fill.style.width)).toBeCloseTo((100 / 2200) * 100, 3);
	});
});
