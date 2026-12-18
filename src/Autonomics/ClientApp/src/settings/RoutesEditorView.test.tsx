import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { blankRoute, toRouteDraft, type RouteDraft } from "./routes";
import { RoutesEditorView } from "./RoutesEditorView";

const river: RouteDraft = toRouteDraft({ name: "River bend", namePattern: "(?i)\\briver\\b", minElevationGainM: 0, maxElevationGainM: 50 });
const hills: RouteDraft = { ...blankRoute(), name: "Hills" };

const edit = (index: number) => userEvent.click(screen.getByRole("button", { name: `Edit route ${index}` }));

describe("RoutesEditorView", () => {
	it("numbers the routes, disables the moves at the ends and keeps a route collapsed until opened", async () => {
		render(<RoutesEditorView routes={[river, hills]} errors={{}} onChange={vi.fn()} />);
		await edit(1);

		expect(screen.getByText(/first route whose name pattern/i)).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Move route 1 up" })).toBeDisabled();
		expect(screen.getByRole("button", { name: "Move route 2 down" })).toBeDisabled();
		expect(screen.getByLabelText("Name (route 1)")).toHaveValue("River bend");
		expect(screen.queryByLabelText("Name (route 2)")).not.toBeInTheDocument();
		expect(screen.getByText("(?i)\\briver\\b · 0–50 m")).toBeInTheDocument();
		expect(screen.getByText("any name · any climb")).toBeInTheDocument();
	});

	it("reports a move, a removal, an addition and an edit", async () => {
		const onChange = vi.fn();
		render(<RoutesEditorView routes={[river, hills]} errors={{}} onChange={onChange} />);

		await userEvent.click(screen.getByRole("button", { name: "Move route 2 up" }));
		expect(onChange).toHaveBeenLastCalledWith([hills, river]);
		await userEvent.click(screen.getByRole("button", { name: "Remove route 1" }));
		expect(onChange).toHaveBeenLastCalledWith([hills]);
		await userEvent.click(screen.getByRole("button", { name: "Add route" }));
		expect(onChange).toHaveBeenLastCalledWith([river, hills, blankRoute()]);
		await edit(1);
		await userEvent.type(screen.getByLabelText("Name (route 1)"), "!");
		expect(onChange).toHaveBeenLastCalledWith([{ ...river, name: "River bend!" }, hills]);
	});

	it("summarises one-sided bands, names a blank route unnamed and closes on a second click", async () => {
		render(<RoutesEditorView routes={[{ ...blankRoute(), name: "Low", minElevationGainM: "5" }, { ...blankRoute(), name: "High", maxElevationGainM: "9" }, blankRoute()]} errors={{}} onChange={vi.fn()} />);

		expect(screen.getByText(/≥ 5 m/)).toBeInTheDocument();
		expect(screen.getByText(/≤ 9 m/)).toBeInTheDocument();
		expect(screen.getByText("any name · any climb")).toBeInTheDocument();
		expect(screen.getByRole("heading", { name: /Route 3 · unnamed/ })).toBeInTheDocument();

		await userEvent.click(screen.getByRole("button", { name: "Edit route 1" }));
		expect(screen.getByLabelText("Name (route 1)")).toBeInTheDocument();
		expect(screen.getByLabelText("Min climb (m) (route 1)")).toHaveAttribute("step", "any");
		await userEvent.click(screen.getByRole("button", { name: "Edit route 1" }));
		expect(screen.queryByLabelText("Name (route 1)")).not.toBeInTheDocument();
	});

	it("marks a name error on the input without a help line", () => {
		render(<RoutesEditorView routes={[river]} errors={{ "runClassification.routes[0].name": "Must not be empty." }} onChange={vi.fn()} />);

		expect(screen.getByLabelText("Name (route 1)")).toHaveAttribute("aria-invalid", "true");
		expect(screen.getByLabelText("Name (route 1)")).toHaveAccessibleDescription("Must not be empty.");
		expect(screen.getByLabelText("Name (route 1)")).toHaveClass("border-bad");
	});

	it("binds a route error to that route's input only, with the errored route open", async () => {
		render(<RoutesEditorView routes={[river, hills]} errors={{ "runClassification.routes[1].namePattern": "Not a valid regex." }} onChange={vi.fn()} />);
		expect(screen.queryByLabelText("Name pattern (route 1)")).not.toBeInTheDocument();

		expect(screen.getByLabelText("Name pattern (route 2)")).toHaveAccessibleDescription(/Not a valid regex\./);
		expect(screen.getByLabelText("Name pattern (route 2)")).toHaveAccessibleDescription(/Regex the Garmin activity name must match; empty matches any name/);
		expect(screen.getByLabelText("Name pattern (route 2)")).toHaveAttribute("aria-invalid", "true");
		expect(screen.getByText("Regex the Garmin activity name must match; empty matches any name")).toBeInTheDocument();
	});
});
