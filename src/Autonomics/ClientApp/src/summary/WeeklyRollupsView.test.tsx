import { render, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { WeeklyRollupsView } from "./WeeklyRollupsView";
import { weeklyCharts } from "./weeklyCharts";
import { week, weeks } from "./testFixtures";

const rows = () => within(screen.getByRole("table", { name: "Weekly rollups" })).getAllByRole("row");
const cells = (row: HTMLElement) =>
	within(row)
		.getAllByRole("cell")
		.map((cell) => cell.textContent?.replace(/\s+/g, " ").trim());

describe("WeeklyRollupsView", () => {
	beforeEach(() => vi.stubGlobal("ResizeObserver", undefined));

	it("lists the newest week first, the clipped first week with its days last", () => {
		render(<WeeklyRollupsView weeks={weeks} />);

		const body = rows().slice(1);
		expect(body.map((row) => cells(row)[0])).toEqual(["2026-08-24", "2026-08-17", "2026-08-10 clipped Aug 14–16 · 3d"]);
		expect(cells(body[2])).toEqual(["2026-08-10 clipped Aug 14–16 · 3d", "50.0", "47.2", "53.0", "80.5 total 43h 00m", "63.0", "28.0", "14.3 km 2 runs", "1", "0 m 0 swims", "310.5", "80.6 kg"]);
	});

	it("shows a dash for a week with no wellness and a real 0.0 km for a rest week", () => {
		render(<WeeklyRollupsView weeks={[week("2026-08-24", { daysWithData: 2 })]} />);

		const row = rows()[1];
		expect(cells(row).slice(1, 7)).toEqual(["—", "—", "—", "—", "—", "—"]);
		expect(cells(row)[7]).toBe("0.0 km 0 runs");
		expect(cells(row)[10]).toBe("—");
		expect(within(row).getAllByTitle("No data in this range").length).toBeGreaterThan(0);
	});

	it("hides the Swim column when no week swam and keeps it when one did", () => {
		const { rerender } = render(<WeeklyRollupsView weeks={[weeks[0], weeks[2]]} />);
		expect(screen.queryByRole("columnheader", { name: "Swim" })).not.toBeInTheDocument();
		expect(within(rows()[1]).getAllByRole("cell")).toHaveLength(11);

		rerender(<WeeklyRollupsView weeks={weeks} />);
		expect(screen.getByRole("columnheader", { name: "Swim" })).toBeInTheDocument();
		expect(within(rows()[1]).getAllByRole("cell")).toHaveLength(12);
		expect(cells(rows()[2])[9]).toBe("800 m 1 swim");
	});

	it("zebra-stripes only a table of more than ten weeks", () => {
		const many = (n: number) => Array.from({ length: n }, (_, i) => week(`2026-01-${String(i + 1).padStart(2, "0")}`));
		const { rerender } = render(<WeeklyRollupsView weeks={many(10)} />);
		expect(
			rows()
				.slice(1)
				.some((row) => row.className.includes("bg-surface-muted")),
		).toBe(false);

		rerender(<WeeklyRollupsView weeks={many(11)} />);
		expect(
			rows()
				.slice(1)
				.some((row) => row.className.includes("bg-surface-muted")),
		).toBe(true);
	});

	it("shows an empty state instead of the table when no week has data", () => {
		render(<WeeklyRollupsView weeks={[week("2026-08-24", { daysWithData: 0 })]} />);

		expect(screen.getByText("No weekly data in this range")).toBeInTheDocument();
		expect(screen.queryByRole("table", { name: "Weekly rollups" })).not.toBeInTheDocument();
	});

	it("keeps the table when a week has sessions but no wellness days", () => {
		render(<WeeklyRollupsView weeks={[week("2026-08-24", { daysWithData: 0, training: { runSessions: 1, runDistanceKm: 5 } })]} />);

		expect(screen.getByRole("table", { name: "Weekly rollups" })).toBeInTheDocument();
		expect(screen.queryByText("No weekly data in this range")).not.toBeInTheDocument();
	});

	it("keeps the table when a week has only a scale reading", () => {
		render(<WeeklyRollupsView weeks={[week("2026-08-24", { daysWithData: 0, body: { weightKg: 80.1 } })]} />);

		expect(screen.getByRole("table", { name: "Weekly rollups" })).toBeInTheDocument();
		expect(screen.queryByText("No weekly data in this range")).not.toBeInTheDocument();
		expect(cells(rows()[1])[10]).toBe("80.1 kg");
	});

	it("keeps the table when a week has only a tape reading", () => {
		render(<WeeklyRollupsView weeks={[week("2026-08-24", { daysWithData: 0, body: { waistCm: 84 } })]} />);

		expect(screen.getByRole("table", { name: "Weekly rollups" })).toBeInTheDocument();
		expect(screen.queryByText("No weekly data in this range")).not.toBeInTheDocument();
		expect(cells(rows()[1])[10]).toBe("—");
	});

	it("counts a body value of 0 as data", () => {
		render(<WeeklyRollupsView weeks={[week("2026-08-24", { daysWithData: 0, body: { visceralFat: 0 } })]} />);

		expect(screen.getByRole("table", { name: "Weekly rollups" })).toBeInTheDocument();
	});

	it("shows an empty state for no weeks", () => {
		render(<WeeklyRollupsView weeks={[]} />);

		expect(screen.getByText("No weekly data in this range")).toBeInTheDocument();
	});

	it("draws the Training and Recovery charts", () => {
		render(<WeeklyRollupsView weeks={weeks} />);

		expect(screen.getByRole("heading", { name: "Training" })).toBeInTheDocument();
		expect(screen.getByRole("heading", { name: "Recovery" })).toBeInTheDocument();
	});
});

describe("weeklyCharts", () => {
	it("gives each chart one unit and series that are all in it", () => {
		const charts = weeklyCharts(weeks);

		expect(charts.map((c) => [c.title, c.unit, c.series.map((s) => s.key)])).toEqual([
			["Training", "km", ["runDistanceKm"]],
			["Recovery", "ms", ["hrvLastNightMs"]],
		]);
		expect(charts[0].data.map((p) => [p.date, p.values.runDistanceKm])).toEqual([
			["2026-08-10", 14.3],
			["2026-08-17", 30],
			["2026-08-24", 0],
		]);
		expect(charts[1].data.map((p) => p.values.hrvLastNightMs)).toEqual([47.2, 49.9, null]);
	});
});
