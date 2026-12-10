import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { throttleSettings } from "../throttle/testFixtures";
import { toValues } from "./form";
import { SettingsFormView, type SettingsFormViewProps } from "./SettingsFormView";

const values = toValues({ throttle: throttleSettings, runClassification: { rules: [] }, targets: { weightMinKg: null, weightMaxKg: null, leanMassFloorKg: null }, updatedAt: null });

function props(overrides: Partial<SettingsFormViewProps> = {}): SettingsFormViewProps {
	return { values, rules: [], errors: {}, formError: null, saving: false, saved: false, pristine: false, onChange: vi.fn(), onRulesChange: vi.fn(), onSubmit: vi.fn(), ...overrides };
}

describe("SettingsFormView", () => {
	it("enables Save when there is something to save and submits through the callback", async () => {
		const onSubmit = vi.fn();
		render(<SettingsFormView {...props({ onSubmit })} />);

		await userEvent.click(screen.getByRole("button", { name: "Save" }));

		expect(onSubmit).toHaveBeenCalledOnce();
	});

	it("disables Save while saving", () => {
		render(<SettingsFormView {...props({ saving: true })} />);

		expect(screen.getByRole("button", { name: "Saving…" })).toBeDisabled();
	});

	it("shows the status and the form error as given", () => {
		render(<SettingsFormView {...props({ saved: true, formError: "Save failed: boom" })} />);

		expect(screen.getByRole("status")).toHaveTextContent("Settings saved");
		expect(screen.getByRole("alert")).toHaveTextContent("Save failed: boom");
	});

	it("reports a changed input with its field id", async () => {
		const onChange = vi.fn();
		render(<SettingsFormView {...props({ onChange })} />);

		await userEvent.type(screen.getByLabelText("Minimum baseline days"), "5");

		expect(onChange).toHaveBeenCalledWith("throttle.minimumBaselineDays", "215");
	});
});
