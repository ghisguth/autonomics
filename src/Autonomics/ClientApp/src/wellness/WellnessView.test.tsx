import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { emptyDay, wellnessResponse } from "./testFixtures";
import { WellnessView } from "./WellnessView";

function renderView(family: string, withTrend = true) {
	return render(<WellnessView family={family} onFamilyChange={() => undefined} data={wellnessResponse([], withTrend)} />);
}

describe("WellnessView", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
	});

	it("marks the family tab and shows its charts and its table", () => {
		renderView("sleep");

		expect(screen.getByRole("button", { name: "Sleep" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("button", { name: "Vitals" })).toHaveAttribute("aria-pressed", "false");
		expect(screen.getByRole("heading", { level: 3, name: "Sleep duration" })).toBeInTheDocument();
		expect(screen.getByRole("heading", { level: 3, name: "Sleep stages" })).toBeInTheDocument();
		expect(screen.queryByRole("heading", { level: 3, name: "VO2 max" })).not.toBeInTheDocument();
		const table = screen.getByRole("table", { name: "Daily wellness" });
		expect(within(table).getByText("7h 30m")).toBeInTheDocument();
		expect(within(table).getByText("7h 00m")).toBeInTheDocument();
		expect(within(screen.getByRole("table", { name: "Sleep duration" })).getByText("7.5")).toBeInTheDocument();
	});

	it("lists the newest day first", () => {
		renderView("sleep");

		const rows = within(screen.getByRole("table", { name: "Daily wellness" })).getAllByRole("row");
		expect(rows[1]).toHaveTextContent("Nov 12");
	});

	it("reports the chosen tab", async () => {
		const onFamilyChange = vi.fn();
		render(<WellnessView family="vo2" onFamilyChange={onFamilyChange} data={wellnessResponse([])} />);

		await userEvent.setup().click(screen.getByRole("button", { name: "Load balance" }));

		expect(onFamilyChange).toHaveBeenCalledWith("load");
	});

	it("shows a null cell as a dash with a title and a real zero as a zero", () => {
		renderView("sleep");

		const row = within(screen.getByRole("table", { name: "Daily wellness" })).getByRole("row", { name: /Nov 12/ });
		expect(within(row).getAllByText("—")[0]).toHaveAttribute("title", "No data in this range");
		expect(within(row).getByText("0")).toBeInTheDocument();
	});

	it("names the hidden days on the checkbox and shows them again when it is cleared", async () => {
		renderView("sleep");
		const table = screen.getByRole("table", { name: "Daily wellness" });
		const box = screen.getByRole("checkbox", { name: "Hide 1 day without data" });

		expect(box).toBeChecked();
		expect(within(table).queryByText("Wed, Nov 11")).not.toBeInTheDocument();

		await userEvent.setup().click(box);

		expect(box).not.toBeChecked();
		expect(within(table).getByText("Wed, Nov 11")).toBeInTheDocument();
	});

	it("counts several hidden days in the plural", () => {
		const data = wellnessResponse([]);
		render(<WellnessView family="sleep" onFamilyChange={() => undefined} data={{ ...data, days: [...data.days, emptyDay("2026-11-13"), emptyDay("2026-11-14")] }} />);

		expect(screen.getByRole("checkbox", { name: "Hide 3 days without data" })).toBeChecked();
	});

	it("shows no checkbox when every day has data", () => {
		const data = wellnessResponse([]);
		render(<WellnessView family="sleep" onFamilyChange={() => undefined} data={{ ...data, days: data.days.filter((day) => day.date !== "2026-11-11") }} />);

		expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
		expect(within(screen.getByRole("table", { name: "Daily wellness" })).getByText("Thu, Nov 12")).toBeInTheDocument();
	});

	it("decodes the training status and the fitness trend", () => {
		renderView("vo2");

		const table = screen.getByRole("table", { name: "Daily wellness" });
		expect(within(table).getByText("Tapering")).toBeInTheDocument();
		expect(within(table).getByText("Improving")).toBeInTheDocument();
	});

	it("shows training status, fitness trend and HRV status as toned chips", () => {
		const { unmount } = renderView("vo2");
		const table = screen.getByRole("table", { name: "Daily wellness" });
		expect(within(table).getByText("Tapering")).toHaveClass("rounded-full", "text-muted");
		expect(within(table).getByText("Improving")).toHaveClass("rounded-full", "text-good");
		unmount();

		renderView("recovery");

		const chip = within(screen.getByRole("table", { name: "Daily wellness" })).getByText("Balanced");
		expect(chip).toHaveClass("rounded-full", "bg-good-subtle", "text-good");
		expect(screen.queryByText("BALANCED")).not.toBeInTheDocument();
	});

	it("draws the VO2 chart with its phases and lists them with the real dates and a signed change", () => {
		renderView("vo2");

		expect(screen.getByRole("heading", { level: 3, name: "VO2 max" })).toBeInTheDocument();
		const bands = screen.getByRole("list", { name: "VO2 max bands" });
		expect(
			within(bands)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Improvement: Nov 10–11", "Decline: Nov 12"]);
		const phases = screen.getByRole("table", { name: "VO2 phases" });
		const rows = within(phases).getAllByRole("row");
		expect(rows).toHaveLength(3);
		expect(within(rows[2]).getByText("Improvement")).toBeInTheDocument();
		expect(within(rows[2]).getByText("Tue, Oct 20")).toBeInTheDocument();
		expect(within(rows[2]).getByText("+1.0")).toBeInTheDocument();
		expect(within(rows[1]).getByText("Decline")).toBeInTheDocument();
		expect(within(rows[1]).getByText("-0.4")).toBeInTheDocument();
		expect(within(rows[2]).getByText("—")).toHaveAttribute("title", "No data in this range");
	});

	it("draws the measured VO2 days as points and the rolling mean as a line", () => {
		const { container } = renderView("vo2");

		const width = (name: string) => Number(container.querySelector(`.recharts-line-curve[name="${name}"]`)?.getAttribute("stroke-width"));
		expect(width("Measured")).toBe(0);
		expect(width("Rolling mean")).toBe(2);
		expect(container.querySelector(".recharts-bar")).toBeNull();
	});

	it("says there is no data when the API sent no VO2 trend", () => {
		renderView("vo2", false);

		expect(screen.getByText("No data in this range", { selector: "p" })).toBeInTheDocument();
		expect(screen.queryByRole("table", { name: "VO2 phases" })).not.toBeInTheDocument();
	});

	it("stacks the charts one per row at the page width", () => {
		const { container } = renderView("sleep");

		expect(container.querySelector(".lg\\:grid-cols-2")).toBeNull();
	});
});
