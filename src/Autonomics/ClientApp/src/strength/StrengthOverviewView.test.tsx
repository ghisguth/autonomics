import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StrengthOverviewView } from "./StrengthOverviewView";
import { strength } from "./testFixtures";

describe("StrengthOverviewView", () => {
	it("shows the sessions, cadence, sets per week and work time as the API gave them", () => {
		render(<StrengthOverviewView data={strength} />);

		expect(screen.getAllByRole("group").map((group) => group.getAttribute("aria-label"))).toEqual(["Sessions", "Cadence", "Sets per week", "Work time"]);
		expect(screen.queryByRole("group", { name: "Total tonnage" })).not.toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Sessions" })).getByText("4")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Sessions" })).getByText("over 8 days")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Cadence" })).getByText("3.5 /wk")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Sets per week" })).getByText("4.2 /wk")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Work time" })).getByText("39 min/wk")).toBeInTheDocument();
	});

	it("keeps the cards two by two on a phone", () => {
		render(<StrengthOverviewView data={strength} />);

		expect(screen.getByRole("group", { name: "Sessions" }).parentElement).toHaveClass("grid-cols-2", "xl:grid-cols-4");
	});

	it("links each routine as a pill with its session count to its section", () => {
		render(<StrengthOverviewView data={strength} />);

		const pills = within(screen.getByRole("navigation", { name: "Routines" })).getAllByRole("link");
		expect(pills.map((pill) => [pill.textContent, pill.getAttribute("href")])).toEqual([
			["Full Body A ×3", "#routine-0"],
			["Full Body B ×1", "#routine-1"],
		]);
		expect(pills[0]).toHaveClass("min-h-11", "focus-visible:outline-brand");
	});

	it("says so when the range has no session", () => {
		render(<StrengthOverviewView data={{ ...strength, sessions: 0, spanDays: 0, sessionsPerWeek: null, totalTonnageKg: null, setsPerWeek: null, workMinutesPerWeek: null, routines: [] }} />);

		expect(screen.getByText("No strength sessions in this range")).toBeInTheDocument();
		expect(screen.queryByRole("group")).not.toBeInTheDocument();
	});

	it("shows done against the plan on the Sessions card and the target on the Cadence card", () => {
		render(<StrengthOverviewView data={{ ...strength, plannedSessionsPerWeek: 3, plannedSessions: 15.0, compliancePercent: 20.0 }} />);

		expect(within(screen.getByRole("group", { name: "Sessions" })).getByText("of 15.0 planned (20.0%) · over 8 days")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Cadence" })).getByText("target 3 /wk")).toBeInTheDocument();
	});

	it("keeps the plan out of the cards when nothing is planned", () => {
		render(<StrengthOverviewView data={strength} />);

		expect(within(screen.getByRole("group", { name: "Sessions" })).getByText("over 8 days")).toBeInTheDocument();
		expect(screen.queryByText(/planned|target/)).not.toBeInTheDocument();
	});

	it("shows the planned gap in the empty state when a plan exists", () => {
		render(
			<StrengthOverviewView
				data={{ ...strength, sessions: 0, spanDays: 0, sessionsPerWeek: null, totalTonnageKg: null, setsPerWeek: null, workMinutesPerWeek: null, routines: [], plannedSessionsPerWeek: 3, plannedSessions: 15.0, compliancePercent: 0 }}
			/>,
		);

		expect(screen.getByText("No strength sessions in this range — of 15.0 planned (0.0%)")).toBeInTheDocument();
	});

	it("shows a dash for a missing sets or work time rate", () => {
		render(<StrengthOverviewView data={{ ...strength, setsPerWeek: null, workMinutesPerWeek: null }} />);

		expect(within(screen.getByRole("group", { name: "Sets per week" })).getByText("—")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Work time" })).getByText("—")).toBeInTheDocument();
	});

	it("keeps a single session singular", () => {
		render(<StrengthOverviewView data={{ ...strength, sessions: 1, spanDays: 1, sessionsPerWeek: 0.1, routines: [strength.routines[1]] }} />);

		expect(screen.getByText("over 1 day")).toBeInTheDocument();
	});
});
