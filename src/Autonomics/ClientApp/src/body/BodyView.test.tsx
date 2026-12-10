import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { BodyView } from "./BodyView";
import { readings } from "./testFixtures";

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
		expect(within(table).getByRole("columnheader", { name: "Waist (cm)" })).toBeInTheDocument();
		expect(within(table).queryByRole("columnheader", { name: "Weight (kg)" })).not.toBeInTheDocument();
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
});
