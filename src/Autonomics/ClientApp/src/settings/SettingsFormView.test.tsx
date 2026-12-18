import { fireEvent, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { throttleSettings } from "../throttle/testFixtures";
import { toValues } from "./form";
import { EXCLUDED_TAGS_HELP, SettingsFormView, type SettingsFormViewProps } from "./SettingsFormView";

const values = toValues({
	throttle: throttleSettings,
	runClassification: { cadenceLockHrBpm: 162, cadenceLockPaceSPerKm: 390, z2MaxAvgHrBpm: 130, z2MaxZ4Min: 5, rules: [], routes: [] },
	targets: { weightMinKg: null, weightMaxKg: null, leanMassFloorKg: null, plannedQualityRunsPerWeek: 1, plannedLongRunsPerWeek: 1, plannedStrengthSessionsMin: 2, plannedStrengthSessionsPerWeek: 3 },
	strength: { exercises: [] },
	trainingCalendar: { blocks: [] },
	updatedAt: null,
});

function props(overrides: Partial<SettingsFormViewProps> = {}): SettingsFormViewProps {
	return {
		values,
		rules: [],
		routes: [],
		strength: [],
		calendar: [],
		errors: {},
		saved: false,
		rulesChanged: false,
		onChange: vi.fn(),
		onRulesChange: vi.fn(),
		onRoutesChange: vi.fn(),
		onStrengthChange: vi.fn(),
		onCalendarChange: vi.fn(),
		onSubmit: vi.fn(),
		...overrides,
	};
}

describe("SettingsFormView", () => {
	it("submits through the callback when Enter is pressed in an input, and the form has the id the Save bar targets", async () => {
		const onSubmit = vi.fn();
		const { container } = render(<SettingsFormView {...props({ onSubmit })} />);

		fireEvent.submit(container.querySelector("form") as HTMLFormElement);

		expect(onSubmit).toHaveBeenCalledOnce();
		expect(container.querySelector("form")).toHaveAttribute("id", "settings-form");
		expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
	});

	it("shows no outcome line until a save went through", () => {
		render(<SettingsFormView {...props({ rulesChanged: true })} />);

		expect(screen.queryByRole("status")).not.toBeInTheDocument();
	});

	it("hints at the rep-range absence until an exercise has one", () => {
		render(<SettingsFormView {...props()} />);

		expect(screen.getByText(/No exercise has a rep range yet/)).toBeInTheDocument();
	});

	it("shows the weekly template as whole numbers with the stored defaults", () => {
		render(<SettingsFormView {...props()} />);

		const card = screen.getByRole("group", { name: "Weekly template" });
		for (const [label, value] of [
			["Planned quality runs /wk", "1"],
			["Planned long runs /wk", "1"],
			["Strength minimum /wk", "2"],
			["Planned strength sessions /wk", "3"],
		] as const) {
			const input = within(card).getByLabelText(label);
			expect(input).toHaveValue(Number(value));
			expect(input).toHaveAttribute("step", "1");
		}
	});

	it("says Settings saved only when the rules did not change", () => {
		render(<SettingsFormView {...props({ saved: true })} />);

		expect(screen.getByRole("status")).toHaveTextContent("Settings saved");
		expect(screen.queryByRole("button", { name: "Reprocess activities" })).not.toBeInTheDocument();
	});

	it("says the activities were reprocessed when the saved rules changed", () => {
		render(<SettingsFormView {...props({ saved: true, rulesChanged: true })} />);

		expect(screen.getByText("Activities reprocessed with the new rules")).toBeInTheDocument();
		expect(screen.queryByRole("button", { name: "Reprocess activities" })).not.toBeInTheDocument();
	});

	it("reports a changed input with its field id", async () => {
		const onChange = vi.fn();
		render(<SettingsFormView {...props({ onChange })} />);

		await userEvent.type(screen.getByLabelText("Minimum baseline days"), "5");

		expect(onChange).toHaveBeenCalledWith("throttle.minimumBaselineDays", "215");
	});

	it("gives every card an in-card h2 and keeps the groups named", () => {
		render(<SettingsFormView {...props()} />);

		for (const name of ["Readiness Throttle", "Personal targets", "Run classification"]) {
			expect(within(screen.getByRole("group", { name })).getByRole("heading", { level: 2, name })).toBeInTheDocument();
		}
	});

	it("shows the two planned-Z2 ceiling fields with their help lines", () => {
		render(<SettingsFormView {...props()} />);

		const group = screen.getByRole("group", { name: "Planned Z2" });
		expect(within(group).getByLabelText("Planned Z2 heart rate ceiling (bpm)")).toHaveValue(130);
		expect(within(group).getByLabelText("Planned Z2 Z4 limit (min)")).toHaveValue(5);
		expect(screen.getByLabelText("Planned Z2 heart rate ceiling (bpm)")).toHaveAttribute("step", "1");
		expect(screen.getByLabelText("Planned Z2 Z4 limit (min)")).toHaveAttribute("step", "any");
		expect(screen.getByLabelText("Planned Z2 Z4 limit (min)")).toHaveAccessibleDescription("Long Z2 runs with more Z4 time than this are flagged and leave the long-run comparison; 0 to 120, and 0 allows none");
	});

	it("describes the HRV status field by its help line and its error, both linked", () => {
		const { rerender } = render(<SettingsFormView {...props()} />);
		const field = screen.getByLabelText("Bad HRV status days");

		expect(field).toHaveAccessibleDescription("Days in the status window with HRV status LOW, UNBALANCED or POOR that fire the signal");

		rerender(<SettingsFormView {...props({ errors: { "throttle.hrvStatusMinimumDays": "Must be 1 to 7." } })} />);

		expect(screen.getByLabelText("Bad HRV status days")).toHaveAccessibleDescription("Days in the status window with HRV status LOW, UNBALANCED or POOR that fire the signal Must be 1 to 7.");
	});

	it("shows the six day tags as checkboxes under Leave out of the baseline and sends the set in enum order", async () => {
		const onChange = vi.fn();
		const tagValues = { ...values, "throttle.baselineExcludedTags": "illness,race" };
		const { rerender } = render(<SettingsFormView {...props({ values: tagValues, onChange })} />);
		const group = screen.getByRole("group", { name: "Leave out of the baseline" });
		const boxes = within(group).getAllByRole("checkbox");

		expect(boxes).toHaveLength(6);
		expect(boxes.map((box) => box.closest("label")?.textContent?.trim())).toEqual(["Illness", "Travel", "Alcohol", "Injury", "Race", "Fast"]);
		expect(boxes[0]).toBeChecked();
		expect(boxes[1]).not.toBeChecked();
		expect(boxes[4]).toBeChecked();
		expect(group).toHaveAccessibleDescription(EXCLUDED_TAGS_HELP);

		await userEvent.click(boxes[1]);
		expect(onChange).toHaveBeenCalledWith("throttle.baselineExcludedTags", "illness,travel,race");
		await userEvent.click(boxes[0]);
		expect(onChange).toHaveBeenCalledWith("throttle.baselineExcludedTags", "race");

		rerender(<SettingsFormView {...props({ values: tagValues, errors: { "throttle.baselineExcludedTags": "Must not list a tag twice." } })} />);
		expect(screen.getByRole("group", { name: "Leave out of the baseline" })).toHaveAccessibleDescription(`${EXCLUDED_TAGS_HELP} Must not list a tag twice.`);
	});

	it("renders the help line under its input, with the label first and the description list unchanged", () => {
		const { container } = render(<SettingsFormView {...props({ errors: { "throttle.baselineGapDays": "Must be between 0 and 365." } })} />);
		const label = container.querySelector('label[for="throttle.baselineGapDays"]');
		const field = screen.getByLabelText("Baseline gap (days)");
		const help = document.getElementById("throttle.baselineGapDays-help");
		const error = document.getElementById("throttle.baselineGapDays-error");

		expect(label).not.toBeNull();
		expect(help).not.toBeNull();
		expect(error).not.toBeNull();
		expect(label!.compareDocumentPosition(field) & Node.DOCUMENT_POSITION_FOLLOWING).not.toBe(0);
		expect(field.compareDocumentPosition(help!) & Node.DOCUMENT_POSITION_FOLLOWING).not.toBe(0);
		expect(help!.compareDocumentPosition(error!) & Node.DOCUMENT_POSITION_FOLLOWING).not.toBe(0);
		expect(field).toHaveAttribute("aria-describedby", "throttle.baselineGapDays-help throttle.baselineGapDays-error");
	});

	it("aligns every row's inputs at the top: the help-bearing grid and the targets grid start-align their cells", () => {
		render(<SettingsFormView {...props()} />);
		const gapGrid = screen.getByLabelText("Baseline gap (days)").closest("div.grid");
		const hrvGrid = screen.getByLabelText("Bad HRV status days").closest("div.grid");
		const targetsGrid = screen.getByLabelText("Weight band low (kg)").closest("div.grid");

		expect(gapGrid).not.toBeNull();
		expect(hrvGrid).not.toBeNull();
		expect(targetsGrid).not.toBeNull();
		for (const grid of [gapGrid, hrvGrid, targetsGrid]) {
			expect(grid!.className).toContain("items-start");
			expect(grid!.className).not.toContain("items-end");
		}
	});

	it("shows the baseline gap as a whole-day field with its help line, and links the server's range message", () => {
		const { rerender } = render(<SettingsFormView {...props()} />);
		const field = screen.getByLabelText("Baseline gap (days)");

		expect(field).toHaveValue(28);
		expect(field).toHaveAttribute("step", "1");
		expect(field).toHaveAccessibleDescription("Recent days the baseline leaves out, so a long dip cannot pull its own baseline down; 0 includes them");

		rerender(<SettingsFormView {...props({ errors: { "throttle.baselineGapDays": "Must be between 0 and 365." } })} />);

		expect(screen.getByLabelText("Baseline gap (days)")).toHaveAttribute("aria-invalid", "true");
		expect(screen.getByLabelText("Baseline gap (days)")).toHaveAccessibleDescription("Recent days the baseline leaves out, so a long dip cannot pull its own baseline down; 0 includes them Must be between 0 and 365.");
	});
});
