import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { blankRule, toRuleDraft, type RuleDraft } from "./rules";
import { RunRulesEditorView } from "./RunRulesEditorView";

const first: RuleDraft = { ...blankRule(), name: "Easy" };
const second: RuleDraft = { ...blankRule(), name: "Hard" };

describe("RunRulesEditorView", () => {
	it("numbers the rules and disables the moves at the ends", () => {
		render(<RunRulesEditorView rules={[first, second]} errors={{}} onChange={vi.fn()} />);

		expect(screen.getByText(/first match wins/)).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Move rule 1 up" })).toBeDisabled();
		expect(screen.getByRole("button", { name: "Move rule 2 down" })).toBeDisabled();
		expect(screen.getByLabelText("Name (rule 2)")).toHaveValue("Hard");
		expect(screen.getByLabelText("Min distance (m) (rule 1)")).toHaveAttribute("step", "any");
		expect(screen.getByLabelText("HR zone (1-5) (rule 1)")).toHaveAttribute("step", "1");
	});

	it("reports a move, a removal, an addition and an edit", async () => {
		const onChange = vi.fn();
		render(<RunRulesEditorView rules={[first, second]} errors={{}} onChange={onChange} />);

		await userEvent.click(screen.getByRole("button", { name: "Move rule 2 up" }));
		expect(onChange).toHaveBeenLastCalledWith([second, first]);
		await userEvent.click(screen.getByRole("button", { name: "Remove rule 1" }));
		expect(onChange).toHaveBeenLastCalledWith([second]);
		await userEvent.click(screen.getByRole("button", { name: "Add rule" }));
		expect(onChange).toHaveBeenLastCalledWith([first, second, blankRule()]);
		await userEvent.type(screen.getByLabelText("Name (rule 1)"), "!");
		expect(onChange).toHaveBeenLastCalledWith([{ ...first, name: "Easy!" }, second]);
	});

	it("binds a rule error to that rule's input only", () => {
		render(<RunRulesEditorView rules={[first, second]} errors={{ "runClassification.rules[1].namePattern": "Not a valid regex." }} onChange={vi.fn()} />);

		expect(screen.getByLabelText("Name regex (rule 2)")).toHaveAccessibleDescription("Not a valid regex.");
		expect(screen.getByLabelText("Name regex (rule 2)")).toHaveAttribute("aria-invalid", "true");
		expect(screen.getByLabelText("Name regex (rule 1)")).toHaveAttribute("aria-invalid", "false");
	});

	it("shows a structured rule as its choice", () => {
		const draft = toRuleDraft({
			...{
				name: "S",
				workoutType: "intervals",
				typeKeys: ["running", "trail_running"],
				minDistanceM: null,
				maxDistanceM: null,
				minDurationS: null,
				maxDurationS: null,
				minElevationGainMPerKm: null,
				maxElevationGainMPerKm: null,
				zone: null,
				minZoneS: null,
				namePattern: null,
			},
			structuredWorkout: true,
		});
		render(<RunRulesEditorView rules={[draft]} errors={{}} onChange={vi.fn()} />);

		expect(screen.getByLabelText("Structured workout (rule 1)")).toHaveValue("structured");
		expect(screen.getByLabelText("Type keys (rule 1)")).toHaveValue("running, trail_running");
		expect(screen.getByLabelText("Workout type (rule 1)")).toHaveValue("intervals");
	});
});
