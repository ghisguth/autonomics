import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StrengthOverviewView } from "./StrengthOverviewView";
import { strength } from "./testFixtures";

describe("StrengthOverviewView", () => {
	it("shows the cadence, the tonnage and the routine counts as the API gave them", () => {
		render(<StrengthOverviewView data={strength} />);

		expect(within(screen.getByRole("group", { name: "Sessions" })).getByText("4")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Sessions" })).getByText("over 8 days")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Cadence" })).getByText("3.5 /wk")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Total tonnage" })).getByText("20,842.1 kg")).toBeInTheDocument();
		expect(within(screen.getByRole("group", { name: "Routines" })).getByText("Full Body A ×3, Full Body B ×1")).toBeInTheDocument();
	});

	it("says so when the range has no session", () => {
		render(<StrengthOverviewView data={{ ...strength, sessions: 0, spanDays: 0, sessionsPerWeek: null, totalTonnageKg: null, routines: [] }} />);

		expect(screen.getByText("No strength sessions in this range")).toBeInTheDocument();
		expect(screen.queryByRole("group")).not.toBeInTheDocument();
	});

	it("explains a missing tonnage when every set is bodyweight", () => {
		render(<StrengthOverviewView data={{ ...strength, totalTonnageKg: null }} />);

		expect(within(screen.getByRole("group", { name: "Total tonnage" })).getByText("—")).toHaveAttribute("title", "No weighted sets");
	});

	it("keeps a single session singular", () => {
		render(<StrengthOverviewView data={{ ...strength, sessions: 1, spanDays: 1, sessionsPerWeek: 0.1, routines: [strength.routines[1]] }} />);

		expect(screen.getByText("over 1 day")).toBeInTheDocument();
	});
});
