import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { GoalCard } from "./GoalCard";
import { bodyGoal } from "./testFixtures";

describe("GoalCard", () => {
	it.each([
		["belowFloor", "text-bad", "Below the floor"],
		["nearFloor", "text-caution", "Near the floor"],
		["losingLean", "text-caution", "Losing lean mass"],
		["ok", "text-good", "Lean mass OK"],
		["unknown", "text-muted", "No data"],
	] as const)("maps leanStatus %s to the %s chip %s", (leanStatus, textClass, label) => {
		render(<GoalCard goal={{ ...bodyGoal, leanStatus }} />);

		expect(screen.getByText(label)).toHaveClass("rounded-full", textClass);
	});

	it("carries the band clause, the rate and the ETA on the weight line, separated by ' · ' and the rate labelled as a trend", () => {
		render(<GoalCard goal={bodyGoal} />);

		expect(screen.getByText("81.9 kg ·")).toBeInTheDocument();
		expect(screen.getByText("6.9 kg above the band ·")).toBeInTheDocument();
		expect(screen.getByText("trend -0.5 kg/week ·")).toBeInTheDocument();
		expect(screen.getByText("reaching the band by Mar 7, 2027")).toBeInTheDocument();
	});

	it("keeps the trend label when the rate is null", () => {
		render(<GoalCard goal={{ ...bodyGoal, weightRateKgPerWeek: null, bandEta: null }} />);

		expect(screen.getByText("trend")).toBeInTheDocument();
		expect(screen.getByText("—")).toHaveAttribute("title", "No data in this range");
	});

	it("keeps the separator off the head of a wrapped line: no clause on the weight line starts with '·'", () => {
		render(<GoalCard goal={bodyGoal} />);

		const line = screen.getByText("Weight").parentElement;
		expect(line).not.toBeNull();
		for (const child of line?.children ?? []) {
			expect((child.textContent ?? "").trimStart().startsWith("·")).toBe(false);
		}
	});

	it("says inside the band in it and draws no band clause when the position is unknown", () => {
		const { rerender } = render(<GoalCard goal={{ ...bodyGoal, bandPosition: "inBand", bandDistanceKg: 0, bandEta: null }} />);

		expect(screen.getByText("inside the band ·")).toBeInTheDocument();
		expect(screen.queryByText(/above the band|below the band/)).not.toBeInTheDocument();
		expect(screen.queryByText(/reaching the band/)).not.toBeInTheDocument();

		rerender(<GoalCard goal={{ ...bodyGoal, bandPosition: "unknown", bandDistanceKg: null, bandEta: null }} />);

		expect(screen.queryByText(/inside the band|above the band|below the band/)).not.toBeInTheDocument();
		expect(screen.queryByText(/reaching the band/)).not.toBeInTheDocument();
	});

	it("says once that the goal is unavailable when the read failed", () => {
		render(<GoalCard error={new Error("read failed")} />);

		const alerts = screen.getAllByRole("alert");
		expect(alerts).toHaveLength(1);
		expect(alerts[0]).toHaveTextContent("Goal unavailable: read failed");
	});

	it("says No floor saved when the status is unknown and no floor is saved", () => {
		render(<GoalCard goal={{ ...bodyGoal, leanStatus: "unknown", targets: { ...bodyGoal.targets, leanMassFloorKg: null } }} />);

		expect(screen.getByText("No floor saved")).toHaveClass("rounded-full", "text-muted");
	});

	it("shows the fat-free mass against the floor", () => {
		render(<GoalCard goal={bodyGoal} />);

		expect(screen.getByText("65.5 kg")).toBeInTheDocument();
		expect(screen.getByText("7.5 kg above the floor")).toBeInTheDocument();
	});

	it("renders a null as a dash through Value, never as zero", () => {
		render(<GoalCard goal={{ ...bodyGoal, weightTrendKg: null, weightRateKgPerWeek: null, fatFreeTrendKg: null, floorMarginKg: null }} />);

		const dashes = screen.getAllByText("—");
		expect(dashes).toHaveLength(3);
		for (const dash of dashes) {
			expect(dash).toHaveAttribute("title", "No data in this range");
		}
		expect(screen.queryByText(/0 kg/)).not.toBeInTheDocument();
		expect(screen.queryByText("7.5 kg above the floor")).not.toBeInTheDocument();
	});
});
