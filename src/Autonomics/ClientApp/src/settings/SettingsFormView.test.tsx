import { fireEvent, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { throttleSettings } from "../throttle/testFixtures";
import { toValues } from "./form";
import { SettingsFormView, type SettingsFormViewProps } from "./SettingsFormView";

const values = toValues({ throttle: throttleSettings, runClassification: { rules: [] }, targets: { weightMinKg: null, weightMaxKg: null, leanMassFloorKg: null }, updatedAt: null });

const reprocess = { running: false, activityRows: null, error: null, onRun: vi.fn() };

function props(overrides: Partial<SettingsFormViewProps> = {}): SettingsFormViewProps {
	return { values, rules: [], errors: {}, saved: false, rulesChanged: false, reprocess, onChange: vi.fn(), onRulesChange: vi.fn(), onSubmit: vi.fn(), ...overrides };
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

	it("says Settings saved only, without a reprocess prompt, when the rules did not change", () => {
		render(<SettingsFormView {...props({ saved: true })} />);

		expect(screen.getByRole("status")).toHaveTextContent("Settings saved");
		expect(screen.queryByRole("button", { name: "Reprocess activities" })).not.toBeInTheDocument();
		expect(screen.queryByText("Run rules apply after a reprocess")).not.toBeInTheDocument();
	});

	it("offers the reprocess after a rules save and reports its outcome", async () => {
		const onRun = vi.fn();
		const { rerender } = render(<SettingsFormView {...props({ saved: true, rulesChanged: true, reprocess: { ...reprocess, onRun } })} />);

		expect(screen.getByText("Run rules apply after a reprocess")).toBeInTheDocument();
		await userEvent.click(screen.getByRole("button", { name: "Reprocess activities" }));
		expect(onRun).toHaveBeenCalledOnce();

		rerender(<SettingsFormView {...props({ saved: true, rulesChanged: true, reprocess: { ...reprocess, activityRows: 42 } })} />);
		expect(screen.getByText("Reprocessed 42 activities")).toBeInTheDocument();

		rerender(<SettingsFormView {...props({ saved: true, rulesChanged: true, reprocess: { ...reprocess, error: "Reprocess failed: boom" } })} />);
		expect(screen.getByRole("alert")).toHaveTextContent("Reprocess failed: boom");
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

	it("describes the HRV status field by its help line and its error, both linked", () => {
		const { rerender } = render(<SettingsFormView {...props()} />);
		const field = screen.getByLabelText("Bad HRV status days");

		expect(field).toHaveAccessibleDescription("Days in the status window with HRV status LOW, UNBALANCED or POOR that fire the signal");

		rerender(<SettingsFormView {...props({ errors: { "throttle.hrvStatusMinimumDays": "Must be 1 to 7." } })} />);

		expect(screen.getByLabelText("Bad HRV status days")).toHaveAccessibleDescription("Days in the status window with HRV status LOW, UNBALANCED or POOR that fire the signal Must be 1 to 7.");
	});
});
