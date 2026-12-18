import { fireEvent, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useState } from "react";
import { describe, expect, it, vi } from "vitest";
import { TrainingCalendarEditorView } from "./TrainingCalendarEditorView";
import { toCalendarDrafts, type CalendarDraft } from "./trainingCalendar";

function Editor({ blocks, errors = {} }: { blocks: CalendarDraft[]; errors?: Record<string, string> }) {
	const onChange = vi.fn();
	return <TrainingCalendarEditorView blocks={blocks} errors={errors} onChange={onChange} />;
}

function StatefulEditor({ initial = [] }: { initial?: CalendarDraft[] }) {
	const [blocks, setBlocks] = useState(initial);
	return <TrainingCalendarEditorView blocks={blocks} errors={{}} onChange={setBlocks} />;
}

describe("TrainingCalendarEditorView", () => {
	it("hints at the missing block until one is configured", () => {
		render(<Editor blocks={[]} />);

		expect(screen.getByRole("group", { name: "Training calendar" })).toBeInTheDocument();
		expect(screen.getByText(/No block is configured yet/)).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Add block" })).toBeInTheDocument();
	});

	it("edits a block row in place and tells the parent the new drafts", () => {
		const onChange = vi.fn();
		render(<TrainingCalendarEditorView blocks={toCalendarDrafts([{ name: "Spring base", startDate: "2026-03-02", endDate: "2026-04-26", retestDate: "2026-04-12", waveWeeks: ["build", "deload"] }])} errors={{}} onChange={onChange} />);

		const row = screen.getByRole("listitem", { name: "Block 1" });
		expect(within(row).getByLabelText("Name (1)")).toHaveValue("Spring base");
		expect(within(row).getByLabelText("Re-test (1)")).toHaveValue("2026-04-12");
		expect(within(row).getByLabelText("Wave weeks (1)")).toHaveValue("build, deload");

		fireEvent.change(within(row).getByLabelText("Name (1)"), { target: { value: "Summer base" } });

		expect(onChange).toHaveBeenLastCalledWith([{ name: "Summer base", startDate: "2026-03-02", endDate: "2026-04-26", retestDate: "2026-04-12", waveWeeks: "build, deload" }]);
	});

	it("adds and removes rows, keeping the empty hint in step", async () => {
		const user = userEvent.setup();
		render(<StatefulEditor />);

		await user.click(screen.getByRole("button", { name: "Add block" }));
		await user.click(screen.getByRole("button", { name: "Add block" }));
		expect(screen.getAllByRole("listitem")).toHaveLength(2);
		expect(screen.queryByText(/No block is configured yet/)).not.toBeInTheDocument();

		await user.click(screen.getByRole("button", { name: "Remove block 1" }));
		expect(screen.getByRole("listitem", { name: "Block 1" })).toBeInTheDocument();
		expect(within(screen.getByRole("listitem", { name: "Block 1" })).getByLabelText("Name (1)")).toHaveValue("");

		await user.click(screen.getByRole("button", { name: "Remove block 1" }));
		expect(screen.getByText(/No block is configured yet/)).toBeInTheDocument();
	});

	it("marks the field a server error names", () => {
		render(
			<Editor
				blocks={toCalendarDrafts([{ name: "Spring base", startDate: "2026-03-02", endDate: "2026-04-26", retestDate: null, waveWeeks: null }])}
				errors={{ "trainingCalendar.blocks[0].startDate": "Must not overlap an earlier block." }}
			/>,
		);

		const start = screen.getByLabelText("Start (1)");
		expect(start).toHaveAttribute("aria-invalid", "true");
		expect(start).toHaveAccessibleDescription("Must not overlap an earlier block.");
		expect(screen.getByLabelText("Name (1)")).toHaveAttribute("aria-invalid", "false");
	});

	it("documents the wave and the re-test semantics", () => {
		render(<Editor blocks={toCalendarDrafts([{ name: "Spring base", startDate: "2026-03-02", endDate: "2026-04-26", retestDate: null, waveWeeks: null }])} />);

		expect(screen.getByLabelText("Wave weeks (1)")).toHaveAccessibleDescription(/build, deload, push and test weeks repeating from the start date; empty uses the default 8-week wave/);
		expect(screen.getByText(/softens the Readiness Throttle's strength guidance to 2 sets at 3–4 RIR/)).toBeInTheDocument();
	});
});
