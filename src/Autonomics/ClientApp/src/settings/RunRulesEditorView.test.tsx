import { render, screen } from "@testing-library/react";
import { useState } from "react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { blankRule, toRuleDraft, type RuleDraft } from "./rules";
import { RunRulesEditorView } from "./RunRulesEditorView";

const first: RuleDraft = { ...blankRule(), name: "Easy" };
const second: RuleDraft = { ...blankRule(), name: "Hard" };

function Harness({ initial, errors = {} }: { initial: RuleDraft[]; errors?: Record<string, string> }) {
	const [rules, setRules] = useState(initial);
	return <RunRulesEditorView rules={rules} errors={errors} onChange={setRules} />;
}

const edit = (index: number) => userEvent.click(screen.getByRole("button", { name: `Edit rule ${index}` }));

describe("RunRulesEditorView", () => {
	it("numbers the rules and disables the moves at the ends", async () => {
		render(<RunRulesEditorView rules={[first, second]} errors={{}} onChange={vi.fn()} />);
		await edit(1);
		await edit(2);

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
		await edit(1);
		await userEvent.type(screen.getByLabelText("Name (rule 1)"), "!");
		expect(onChange).toHaveBeenLastCalledWith([{ ...first, name: "Easy!" }, second]);
	});

	it("binds a rule error to that rule's input only, with the errored rule open", async () => {
		render(<RunRulesEditorView rules={[first, second]} errors={{ "runClassification.rules[1].namePattern": "Not a valid regex." }} onChange={vi.fn()} />);
		expect(screen.queryByLabelText("Name regex (rule 1)")).not.toBeInTheDocument();
		await edit(1);

		expect(screen.getByLabelText("Name regex (rule 2)")).toHaveAccessibleDescription("Not a valid regex.");
		expect(screen.getByLabelText("Name regex (rule 2)")).toHaveAttribute("aria-invalid", "true");
		expect(screen.getByLabelText("Name regex (rule 1)")).toHaveAttribute("aria-invalid", "false");
	});

	it("shows a structured rule as its choice", async () => {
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
		await edit(1);

		expect(screen.getByLabelText("Structured workout (rule 1)")).toHaveValue("structured");
		expect(screen.getByLabelText("Type keys (rule 1)")).toHaveValue("running, trail_running");
		expect(screen.getByLabelText("Workout type (rule 1)")).toHaveValue("intervals");
	});

	it("starts collapsed with a summary row, expands on Edit and collapses again", async () => {
		render(<Harness initial={[{ ...first, typeKeys: "running", minDistanceM: "15000" }, second]} />);

		expect(screen.getByRole("heading", { level: 3, name: "Rule 1 · Easy · other" })).toBeInTheDocument();
		expect(screen.getByText("running, ≥ 15.0 km")).toBeInTheDocument();
		expect(screen.queryByLabelText("Name (rule 1)")).not.toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Edit rule 1" })).toHaveAttribute("aria-expanded", "false");

		await edit(1);

		expect(screen.getByLabelText("Name (rule 1)")).toHaveValue("Easy");
		expect(screen.getByRole("button", { name: "Edit rule 1" })).toHaveAttribute("aria-expanded", "true");
		expect(screen.queryByLabelText("Name (rule 2)")).not.toBeInTheDocument();

		await edit(1);

		expect(screen.queryByLabelText("Name (rule 1)")).not.toBeInTheDocument();
	});

	it("opens a rule that has an error without a click", () => {
		render(<Harness initial={[first, second]} errors={{ "runClassification.rules[1].name": "Required." }} />);

		expect(screen.queryByLabelText("Name (rule 1)")).not.toBeInTheDocument();
		expect(screen.getByLabelText("Name (rule 2)")).toHaveAccessibleDescription("Required.");
		expect(screen.getByRole("button", { name: "Edit rule 2" })).toHaveAttribute("aria-expanded", "true");
	});

	it("opens an added rule and keeps the open state with the rule through a move and a removal", async () => {
		render(<Harness initial={[first, second]} />);
		await edit(1);

		await userEvent.click(screen.getByRole("button", { name: "Add rule" }));
		expect(screen.getByLabelText("Name (rule 3)")).toHaveValue("");
		expect(screen.queryByLabelText("Name (rule 2)")).not.toBeInTheDocument();

		await userEvent.click(screen.getByRole("button", { name: "Move rule 1 down" }));
		expect(screen.getByLabelText("Name (rule 2)")).toHaveValue("Easy");
		expect(screen.queryByLabelText("Name (rule 1)")).not.toBeInTheDocument();

		await userEvent.click(screen.getByRole("button", { name: "Remove rule 1" }));
		expect(screen.getByLabelText("Name (rule 1)")).toHaveValue("Easy");
		expect(screen.getByLabelText("Name (rule 2)")).toHaveValue("");
	});
});
