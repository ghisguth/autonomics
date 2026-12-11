import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { BodyView } from "./BodyView";
import { emptyReading, readings } from "./testFixtures";

function renderView(family = "scale") {
	return render(<BodyView family={family} onFamilyChange={() => undefined} readings={readings} />);
}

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
		renderView("tape");

		expect(screen.getByRole("button", { name: "Tape" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("heading", { level: 3, name: "Waist-hip ratio" })).toBeInTheDocument();
		expect(screen.queryByRole("heading", { level: 3, name: "Weight" })).not.toBeInTheDocument();
		const table = screen.getByRole("table", { name: "Daily body measurements" });
		expect(within(table).getByRole("columnheader", { name: /^Waist\s?cm$/ })).toBeInTheDocument();
		expect(within(table).queryByRole("columnheader", { name: /^Weight\s?kg$/ })).not.toBeInTheDocument();
		expect(within(table).getAllByRole("row")).toHaveLength(2);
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

	it("shows ten compact charts and no strip on the Tape tab", () => {
		const { container } = renderView("tape");

		expect(container.querySelectorAll("figure")).toHaveLength(10);
		expect(container.querySelectorAll(".lg\\:grid-cols-3 figure")).toHaveLength(10);
		expect(screen.queryByRole("group", { name: "Weight" })).not.toBeInTheDocument();
	});

	it("shows a change that rounds to zero without a sign", () => {
		const pair = [
			{ ...emptyReading("scale", "2026-11-10 07:00:00"), weightKg: 80.04 },
			{ ...emptyReading("scale", "2026-11-12 07:00:00"), weightKg: 80 },
		];
		render(<BodyView family="scale" onFamilyChange={() => undefined} readings={pair} />);

		expect(within(screen.getByRole("group", { name: "Weight" })).getByText("0.0 kg")).toBeInTheDocument();
	});

	it("hides a body column never measured in the range and names it", () => {
		renderView();

		const table = screen.getByRole("table", { name: "Daily body measurements" });
		expect(within(table).getByRole("columnheader", { name: /^Weight\s?kg$/ })).toBeInTheDocument();
		expect(within(table).queryByRole("columnheader", { name: /Bone mass/ })).not.toBeInTheDocument();
		expect(screen.getByText(/Hidden, no data in this range:.*Bone mass/)).toBeInTheDocument();
	});
});
