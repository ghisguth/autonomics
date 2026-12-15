import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { BodyMeasurementDto } from "../api/types";
import { BodyView } from "./BodyView";
import { bodyGoal, emptyReading, readings } from "./testFixtures";

function renderView(family = "scale") {
	return render(<BodyView family={family} onFamilyChange={() => undefined} readings={readings} />);
}

function renderTape(tape: BodyMeasurementDto[]) {
	return render(<BodyView family="tape" onFamilyChange={() => undefined} readings={tape} />);
}

/** The cell texts of the Tape change row for a site, the site name first. */
function changeRow(site: string): (string | null)[] {
	const row = within(screen.getByRole("table", { name: "Tape change" }))
		.getByRole("rowheader", { name: site })
		.closest("tr")!;
	return [...within(row).getAllByRole("rowheader"), ...within(row).getAllByRole("cell")].map((cell) => cell.textContent);
}

const tapeAt = (measuredLocal: string, values: Partial<BodyMeasurementDto>) => ({ ...emptyReading("tape", measuredLocal), ...values });
const twoTapes = [
	tapeAt("2026-11-10 08:00:00", { waistCm: 84.5, bicepsLeftCm: 33, bicepsRightCm: 33.8, thighLeftCm: 55, waistHipRatio: 0.85 }),
	tapeAt("2026-11-12 08:00:00", { waistCm: 84, bicepsLeftCm: 33.5, bicepsRightCm: 32.8, thighLeftCm: 55, waistHipRatio: 0.84 }),
];
const threeTapes = [...twoTapes, tapeAt("2026-11-14 08:00:00", { waistCm: 83.5 })];

describe("BodyView", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	it("shows the last reading of a day by default and every reading when unchecked", async () => {
		renderView();
		const table = screen.getByRole("table", { name: "Daily body measurements" });

		expect(within(table).getAllByRole("row")).toHaveLength(3);
		expect(within(table).getByText("81.2")).toBeInTheDocument();
		expect(within(table).queryByText("80.4")).not.toBeInTheDocument();

		await userEvent.setup().click(screen.getByRole("checkbox", { name: "Last reading of the day" }));

		expect(within(table).getAllByRole("row")).toHaveLength(4);
		expect(within(table).getByText("80.4")).toBeInTheDocument();
		expect(within(table).getByText(/07:05/)).toBeInTheDocument();
	});

	it("lists the newest day first", () => {
		renderView();

		const rows = within(screen.getByRole("table", { name: "Daily body measurements" })).getAllByRole("row");
		expect(rows[1]).toHaveTextContent("80.8");
		expect(rows[2]).toHaveTextContent("81.2");
	});

	it("plots every reading of the day in the Weight chart", () => {
		renderView();

		const rows = within(screen.getByRole("table", { name: "Weight" })).getAllByRole("row");
		expect(rows).toHaveLength(4);
		expect(within(rows[1]).getByText("80.4")).toBeInTheDocument();
		expect(within(rows[2]).getByText("81.2")).toBeInTheDocument();
	});

	it("shows tape columns and charts only on the Tape tab", () => {
		renderTape(threeTapes);

		expect(screen.getByRole("button", { name: "Tape" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("heading", { level: 3, name: "Waist-hip ratio" })).toBeInTheDocument();
		expect(screen.queryByRole("heading", { level: 3, name: "Weight" })).not.toBeInTheDocument();
		const table = screen.getByRole("table", { name: "Daily body measurements" });
		expect(within(table).getByRole("columnheader", { name: /^Waist\s?cm$/ })).toBeInTheDocument();
		expect(within(table).queryByRole("columnheader", { name: /^Weight\s?kg$/ })).not.toBeInTheDocument();
		expect(within(table).getAllByRole("row")).toHaveLength(4);
		expect(within(table).getByText("0.85")).toBeInTheDocument();
	});

	it("reports the chosen tab and dashes a missing value", async () => {
		const onFamilyChange = vi.fn();
		render(<BodyView family="scale" onFamilyChange={onFamilyChange} readings={readings} />);

		expect(within(screen.getByRole("table", { name: "Daily body measurements" })).getAllByText("—")[0]).toHaveAttribute("title", "No data in this range");
		await userEvent.setup().click(screen.getByRole("button", { name: "Tape" }));

		expect(onFamilyChange).toHaveBeenCalledWith("tape");
	});

	it("stacks the charts one per row at the page width", () => {
		const { container } = renderView();

		expect(container.querySelector(".lg\\:grid-cols-2")).toBeNull();
	});

	it("gives the Weight table a Trend column and the fat mass table one row per reading", () => {
		renderView();

		const weight = screen.getByRole("table", { name: "Weight" });
		expect(within(weight).getByRole("columnheader", { name: "Trend (kg)" })).toBeInTheDocument();
		expect(within(weight).getByText("80.3")).toBeInTheDocument();
		const fat = screen.getByRole("table", { name: "Fat mass" });
		expect(within(fat).getAllByRole("row")).toHaveLength(4);
		for (const value of ["14.7", "15.1", "15.3"]) {
			expect(within(fat).getByText(value)).toBeInTheDocument();
		}
		expect(screen.getByRole("table", { name: "Fat-free mass" })).toBeInTheDocument();
		expect(screen.queryByRole("table", { name: "Mass" })).not.toBeInTheDocument();
	});

	it("draws one compact chart per composition metric in a three-column grid", () => {
		const { container } = renderView();

		for (const name of ["Body fat", "Skeletal muscle", "Body water"]) {
			expect(screen.getByRole("heading", { level: 3, name })).toBeInTheDocument();
		}
		const grid = container.querySelector(".lg\\:grid-cols-3");
		expect(grid).not.toBeNull();
		expect(grid?.querySelectorAll("figure")).toHaveLength(3);
		expect(container.querySelector(".recharts-wrapper[height='160']")).not.toBeNull();
	});

	it("shows the change over the range for weight, body fat and fat-free mass without a good or bad tone", () => {
		const { container } = renderView();

		const weight = screen.getByRole("group", { name: "Weight" });
		expect(within(weight).getByText("80.8 kg")).toBeInTheDocument();
		expect(within(weight).getByText("+0.4 kg")).toBeInTheDocument();
		expect(within(weight).getByText("since Nov 10")).toBeInTheDocument();
		const fat = screen.getByRole("group", { name: "Body fat" });
		expect(within(fat).getByText("18.9 %")).toBeInTheDocument();
		expect(within(fat).getByText("+0.7 pp")).toBeInTheDocument();
		const lean = screen.getByRole("group", { name: "Fat-free mass" });
		expect(within(lean).getByText("65.5 kg")).toBeInTheDocument();
		expect(within(lean).getByText("-0.2 kg")).toBeInTheDocument();
		expect(container.querySelector(".text-good, .text-bad")).toBeNull();
	});

	it("shows the goal card above the change strip on the Scale tab and not on the Tape tab", () => {
		const scale = render(<BodyView family="scale" onFamilyChange={() => undefined} readings={readings} goal={bodyGoal} />);
		const tape = render(<BodyView family="tape" onFamilyChange={() => undefined} readings={readings} goal={bodyGoal} />);

		const card = within(scale.container).getByRole("group", { name: "Goal" });
		const strip = within(scale.container).getByRole("group", { name: "Weight" });
		expect(card.compareDocumentPosition(strip) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
		expect(within(tape.container).queryByRole("group", { name: "Goal" })).toBeNull();
	});

	it("shows ten compact charts and no strip on the Tape tab with three tape readings", () => {
		const { container } = renderTape(threeTapes);

		expect(container.querySelectorAll("figure")).toHaveLength(10);
		expect(container.querySelectorAll(".lg\\:grid-cols-3 figure")).toHaveLength(10);
		expect(screen.queryByRole("group", { name: "Weight" })).not.toBeInTheDocument();
	});

	it("shows the change table, not ten one-dot charts, for one tape reading", () => {
		const { container } = renderView("tape");

		expect(screen.getByRole("table", { name: "Tape change" })).toBeInTheDocument();
		expect(changeRow("Waist")).toEqual(["Waist", "—", "84.5", "—"]);
		expect(changeRow("Waist-hip ratio")).toEqual(["Waist-hip ratio", "—", "0.85", "—"]);
		expect(container.querySelectorAll("figure")).toHaveLength(0);
		expect(screen.getByRole("checkbox", { name: "Show charts" })).not.toBeChecked();
	});

	it("dates the First and Last columns and lists the sites in chart order", () => {
		renderTape(twoTapes);

		const table = screen.getByRole("table", { name: "Tape change" });
		expect(within(table).getByRole("columnheader", { name: /^First\s?Nov 10$/ })).toBeInTheDocument();
		expect(within(table).getByRole("columnheader", { name: /^Last\s?Nov 12$/ })).toBeInTheDocument();
		expect(
			within(table)
				.getAllByRole("row")
				.slice(1)
				.map((row) => within(row).getByRole("rowheader").textContent),
		).toEqual(["Neck", "Shoulder", "Chest", "Waist", "Abdomen", "Hip", "Biceps", "Thigh", "Calf", "Waist-hip ratio"]);
		expect(changeRow("Waist")).toEqual(["Waist", "84.5", "84.0", "-0.5"]);
	});

	it("shows a pair as left / right with a signed change and a dash for a missing side", () => {
		renderTape(twoTapes);

		expect(changeRow("Biceps")).toEqual(["Biceps", "33.0 / 33.8", "33.5 / 32.8", "+0.5 / -1.0"]);
		expect(changeRow("Thigh")).toEqual(["Thigh", "55.0 / —", "55.0 / —", "0.0 / —"]);
		expect(changeRow("Waist-hip ratio")).toEqual(["Waist-hip ratio", "0.85", "0.84", "-0.01"]);
	});

	it("swaps the table for the ten charts when Show charts is checked", async () => {
		const { container } = renderView("tape");

		await userEvent.setup().click(screen.getByRole("checkbox", { name: "Show charts" }));

		expect(screen.queryByRole("table", { name: "Tape change" })).not.toBeInTheDocument();
		expect(container.querySelectorAll("figure")).toHaveLength(10);
	});

	it("counts every tape reading, not the last of each day, so the last-of-day box never flips the view", async () => {
		const sameDay = [
			{ ...emptyReading("tape", "2026-11-10 07:00:00"), waistCm: 84 },
			{ ...emptyReading("tape", "2026-11-10 19:00:00", 1), waistCm: 83.5 },
		];
		renderTape(sameDay);
		expect(screen.getByRole("table", { name: "Tape change" })).toBeInTheDocument();

		await userEvent.setup().click(screen.getByRole("checkbox", { name: "Last reading of the day" }));

		expect(screen.getByRole("table", { name: "Tape change" })).toBeInTheDocument();
	});

	it("shows the charts for three readings on two days although the last-of-day rows are two", () => {
		const { container } = renderTape([
			{ ...emptyReading("tape", "2026-11-10 07:00:00"), waistCm: 84 },
			{ ...emptyReading("tape", "2026-11-10 19:00:00", 1), waistCm: 83.5 },
			{ ...emptyReading("tape", "2026-11-11 07:00:00"), waistCm: 83 },
		]);

		expect(screen.queryByRole("table", { name: "Tape change" })).not.toBeInTheDocument();
		expect(container.querySelectorAll("figure")).toHaveLength(10);
	});

	it("shows neither the table nor the toggle with three tape readings, nor on the Scale tab", () => {
		renderTape(threeTapes);
		expect(screen.queryByRole("table", { name: "Tape change" })).not.toBeInTheDocument();
		expect(screen.queryByRole("checkbox", { name: "Show charts" })).not.toBeInTheDocument();
	});

	it.each(["tape", "scale"])("shows the notice alone on the %s tab with no reading in range", (family) => {
		const { container } = render(<BodyView family={family} onFamilyChange={() => undefined} readings={[]} emptyNotice={<p>Nothing here</p>} />);

		expect(screen.getByText("Nothing here")).toBeInTheDocument();
		expect(container.querySelectorAll("figure")).toHaveLength(0);
		expect(screen.queryByRole("table")).not.toBeInTheDocument();
		expect(screen.queryByRole("group", { name: "Weight" })).not.toBeInTheDocument();
		expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Tape" })).toBeInTheDocument();
	});

	it("shows a change that rounds to zero without a sign", () => {
		const pair = [
			{ ...emptyReading("scale", "2026-11-10 07:00:00"), weightKg: 80.04 },
			{ ...emptyReading("scale", "2026-11-12 07:00:00"), weightKg: 80 },
		];
		render(<BodyView family="scale" onFamilyChange={() => undefined} readings={pair} />);

		expect(within(screen.getByRole("group", { name: "Weight" })).getByText("0.0 kg")).toBeInTheDocument();
	});

	// passes-at-base: pins that unset targets draw nothing
	it("draws no target without settings", () => {
		renderView();

		expect(screen.queryAllByRole("list", { name: /references$/ })).toEqual([]);
	});

	it("draws the Settings targets on the Weight and Fat-free mass charts", () => {
		render(<BodyView family="scale" onFamilyChange={() => undefined} readings={readings} targets={{ weightMinKg: 80, weightMaxKg: 82, leanMassFloorKg: 64 }} />);

		const weight = screen.getByRole("list", { name: "Weight references" });
		expect(
			within(weight)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Weight band: 80.0–82.0 kg"]);
		const lean = screen.getByRole("list", { name: "Fat-free mass references" });
		expect(
			within(lean)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Lean mass floor: 64.0 kg"]);
	});

	it("hides a body column never measured in the range and names it", () => {
		renderView();

		const table = screen.getByRole("table", { name: "Daily body measurements" });
		expect(within(table).getByRole("columnheader", { name: /^Weight\s?kg$/ })).toBeInTheDocument();
		expect(within(table).queryByRole("columnheader", { name: /Bone mass/ })).not.toBeInTheDocument();
		expect(screen.getByText(/Hidden, no data in this range:.*Bone mass/)).toBeInTheDocument();
	});
});
