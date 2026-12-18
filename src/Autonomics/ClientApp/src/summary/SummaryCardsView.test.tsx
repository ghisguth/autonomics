import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { SummaryCardsView } from "./SummaryCardsView";
import { emptySummary, summary } from "./testFixtures";

const card = (name: string) => screen.getByRole("group", { name });
const text = (name: string) => card(name).textContent?.replace(/\s+/g, " ").trim();

describe("SummaryCardsView", () => {
	it("shows the key numbers with their units and the coverage", () => {
		render(<SummaryCardsView summary={summary} />);

		expect(screen.getByText("Data on 90 of 97 days")).toBeInTheDocument();
		expect(text("VO2 Max")).toBe("VO2 Max50.0 → 51.5Aug 15 → Nov 10+1.5");
		expect(text("Avg HRV")).toBe("Avg HRV48.5 ms");
		expect(text("Avg RHR")).toBe("Avg RHR52.3 bpm");
		expect(text("Avg Sleep Score")).toBe("Avg Sleep Score81.6 / 100");
		expect(text("Avg Readiness")).toBe("Avg Readiness64.2 / 100");
		expect(text("Avg Stress")).toBe("Avg Stress27.4");
		expect(text("Running")).toBe("Running245.7 km31 runs · 43h 00m");
		expect(text("Strength")).toBe("Strength18 sessions");
		expect(text("Swimming")).toBe("Swimming4 sessions");
		expect(text("Total Load")).toBe("Total Load9120.5");
	});

	it("groups the cards into a Recovery and a Training strip", () => {
		render(<SummaryCardsView summary={summary} />);

		const names = (region: string) =>
			within(screen.getByRole("region", { name: region }))
				.getAllByRole("group")
				.map((group) => group.getAttribute("aria-label"));
		expect(names("Recovery")).toEqual(["VO2 Max", "Avg HRV", "Avg RHR", "Avg Sleep Score", "Avg Readiness", "Avg Stress"]);
		expect(names("Training")).toEqual(["Running", "Strength", "Swimming", "Total Load"]);
	});

	it("sizes the Training grid to its cards: three columns without swims, four with", () => {
		const { rerender } = render(<SummaryCardsView summary={summary} />);
		const grid = () => screen.getByRole("region", { name: "Training" }).querySelector("div");
		expect(grid()).toHaveClass("xl:grid-cols-4");

		rerender(<SummaryCardsView summary={{ ...summary, swimSessions: 0 }} />);
		expect(grid()).toHaveClass("xl:grid-cols-3");
		expect(grid()).not.toHaveClass("xl:grid-cols-4");
	});

	it("colours a rising VO2 Max good and a falling one bad", () => {
		const { rerender } = render(<SummaryCardsView summary={summary} />);
		expect(within(card("VO2 Max")).getByText("+1.5")).toHaveClass("text-good");

		rerender(<SummaryCardsView summary={{ ...summary, vo2Max: { ...summary.vo2Max, change: -0.8 } }} />);
		expect(within(card("VO2 Max")).getByText("-0.8")).toHaveClass("text-bad");

		rerender(<SummaryCardsView summary={{ ...summary, vo2Max: { ...summary.vo2Max, change: 0 } }} />);
		expect(within(card("VO2 Max")).getByText("0.0")).toHaveClass("text-muted");
	});

	it.each([
		[0.04, "0.0", "text-muted"],
		[-0.04, "0.0", "text-muted"],
		[0.05, "+0.1", "text-good"],
		[-0.05, "-0.1", "text-bad"],
	])("colours a VO2 Max change of %s by the value as shown", (change, shown, tone) => {
		render(<SummaryCardsView summary={{ ...summary, vo2Max: { ...summary.vo2Max, change } }} />);

		const classes = within(card("VO2 Max")).getByText(shown).className.split(" ");
		expect(classes.filter((name) => ["text-good", "text-bad", "text-muted"].includes(name))).toEqual([tone]);
	});

	it("shows a dash with a reason for missing wellness and a real zero for no activity", () => {
		render(<SummaryCardsView summary={emptySummary} />);

		for (const name of ["VO2 Max", "Avg HRV", "Avg RHR", "Avg Sleep Score", "Avg Readiness", "Avg Stress"]) {
			expect(within(card(name)).getByTitle("No data in this range")).toHaveTextContent("—");
		}

		expect(text("Running")).toBe("Running0.0 km0 runs · 0h 00m");
		expect(text("Strength")).toBe("Strength0 sessions");
		expect(screen.queryByRole("group", { name: "Swimming" })).not.toBeInTheDocument();
		expect(text("Total Load")).toBe("Total Load0.0");
		expect(screen.getByText("Data on 0 of 97 days")).toBeInTheDocument();
	});

	it("shows a real zero of a nullable average as a number, not a dash", () => {
		render(<SummaryCardsView summary={{ ...summary, stressAvg: 0 }} />);

		expect(text("Avg Stress")).toBe("Avg Stress0.0");
	});

	it("shows the training block card only when the range's last day sits in a block", () => {
		const { rerender } = render(<SummaryCardsView summary={summary} />);
		expect(screen.queryByRole("group", { name: "Training block" })).not.toBeInTheDocument();

		rerender(<SummaryCardsView summary={{ ...summary, trainingCalendar: { blockName: "Spring base", weekNumber: 4, weekType: "deload", retestDate: "2026-11-29", daysUntilRetest: 14 } }} />);
		expect(text("Training block")).toBe("Training blockSpring baseWeek 4 · DeloadRe-test Nov 29, 2026 · 14 days left");
		expect(screen.getByRole("region", { name: "Training" }).querySelector("div")).toHaveClass("xl:grid-cols-5");
		expect(within(screen.getByRole("region", { name: "Training" })).getAllByRole("group")[0]).toHaveAttribute("aria-label", "Training block");
	});

	it("reads the re-test countdown as today, and drops it once the date has passed", () => {
		const { rerender } = render(<SummaryCardsView summary={{ ...summary, trainingCalendar: { blockName: "Spring base", weekNumber: 4, weekType: "test", retestDate: "2026-11-18", daysUntilRetest: 0 } }} />);
		expect(text("Training block")).toBe("Training blockSpring baseWeek 4 · TestRe-test Nov 18, 2026 · today");

		rerender(<SummaryCardsView summary={{ ...summary, trainingCalendar: { blockName: "Spring base", weekNumber: 4, weekType: "test", retestDate: "2026-11-18", daysUntilRetest: null } }} />);
		expect(text("Training block")).toBe("Training blockSpring baseWeek 4 · TestRe-test Nov 18, 2026");

		rerender(<SummaryCardsView summary={{ ...summary, trainingCalendar: { blockName: "Spring base", weekNumber: 4, weekType: "build", retestDate: null, daysUntilRetest: null } }} />);
		expect(text("Training block")).toBe("Training blockSpring baseWeek 4 · Build");
	});
});
