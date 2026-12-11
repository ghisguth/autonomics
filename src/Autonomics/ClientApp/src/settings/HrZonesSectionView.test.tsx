import { fireEvent, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { HrZoneProfileDto } from "../api/types";
import { emptyHrZoneValues } from "./hrZones";
import { HrZonesSectionView, type HrZonesSectionViewProps } from "./HrZonesSectionView";

const profile: HrZoneProfileDto = { id: 2, validFrom: "2026-06-01", method: "hrr", maxHrBpm: 190, restingHrBpm: 50, z1Floor: 100, z2Floor: 120, z3Floor: 140, z4Floor: 160, z5Floor: 175, note: null };

function props(overrides: Partial<HrZonesSectionViewProps> = {}): HrZonesSectionViewProps {
	return {
		profiles: [],
		values: emptyHrZoneValues,
		errors: {},
		formError: null,
		saving: false,
		editing: null,
		reprocessing: false,
		reprocessed: null,
		reprocessFailure: null,
		onChange: vi.fn(),
		onSubmit: vi.fn(),
		onEdit: vi.fn(),
		onCancel: vi.fn(),
		onRetry: vi.fn(),
		...overrides,
	};
}

describe("HrZonesSectionView", () => {
	it("explains an empty history", () => {
		render(<HrZonesSectionView {...props()} />);

		expect(screen.getByText(/activities have no HR zones until a profile is added and activities are reprocessed/)).toBeInTheDocument();
		expect(screen.queryByRole("table")).not.toBeInTheDocument();
	});

	it("lists the history with labelled methods, bare floors under bpm headers and a dash for a missing note, and an Edit button per row", () => {
		render(<HrZonesSectionView {...props({ profiles: [profile, { ...profile, id: 1, validFrom: "2026-01-01", method: "percentMax", note: "Lab test" }] })} />);

		const rows = screen.getAllByRole("row");
		expect(rows).toHaveLength(3);
		expect(within(rows[1]).getByText("Heart rate reserve")).toBeInTheDocument();
		expect(within(rows[1]).getByText("175")).toBeInTheDocument();
		expect(within(rows[1]).queryByText(/bpm/)).not.toBeInTheDocument();
		expect(screen.getByRole("columnheader", { name: "Max HR bpm" })).toBeInTheDocument();
		expect(screen.getByRole("columnheader", { name: "Z5 bpm" })).toBeInTheDocument();
		expect(within(rows[1]).getByText("—")).toBeInTheDocument();
		expect(within(rows[2]).getByText("Lab test")).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Edit 2026-06-01" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Edit 2026-01-01" })).toBeInTheDocument();
		expect(screen.queryByRole("button", { name: /delete|remove/i })).not.toBeInTheDocument();
	});

	it("binds a field error and requires the floors for garmin", () => {
		render(<HrZonesSectionView {...props({ values: { ...emptyHrZoneValues, method: "garmin" }, errors: { restingHrBpm: "Must be below max." } })} />);

		expect(screen.getByLabelText("Resting HR (bpm)")).toHaveAccessibleDescription("Must be below max.");
		expect(screen.getByLabelText("Resting HR (bpm)")).toHaveAttribute("aria-invalid", "true");
		expect(screen.getByLabelText("Z1 floor (bpm)")).toBeRequired();
		expect(screen.getByLabelText("Z1 floor (bpm)")).toHaveAttribute("step", "1");
	});

	it("submits and reports changes by field id", async () => {
		const onSubmit = vi.fn();
		const onChange = vi.fn();
		render(<HrZonesSectionView {...props({ onSubmit, onChange })} />);

		await userEvent.type(screen.getByLabelText("Max HR (bpm)"), "1");
		await userEvent.click(screen.getByRole("button", { name: "Add profile" }));

		expect(onChange).toHaveBeenCalledWith("maxHrBpm", "1");
		expect(onSubmit).toHaveBeenCalledOnce();
	});

	it("reports the row to edit when its Edit button is clicked", async () => {
		const onEdit = vi.fn();
		render(<HrZonesSectionView {...props({ profiles: [profile], onEdit })} />);

		await userEvent.click(screen.getByRole("button", { name: "Edit 2026-06-01" }));

		expect(onEdit).toHaveBeenCalledWith(profile);
	});

	it("shows the Add form with its heading when not editing", () => {
		render(<HrZonesSectionView {...props()} />);

		expect(screen.getByRole("heading", { name: "Add a profile" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Add profile" })).toBeInTheDocument();
		expect(screen.queryByRole("button", { name: "Cancel" })).not.toBeInTheDocument();
		expect(screen.getByLabelText("Valid from")).not.toHaveAttribute("readonly");
	});

	it("edits with a read-only date that ignores typing, a Save changes button and a Cancel", async () => {
		const onChange = vi.fn();
		const onCancel = vi.fn();
		render(<HrZonesSectionView {...props({ profiles: [profile], editing: "2026-06-01", values: { ...emptyHrZoneValues, validFrom: "2026-06-01", maxHrBpm: "190" }, onChange, onCancel })} />);

		expect(screen.getByRole("heading", { name: "Edit the profile valid from 2026-06-01" })).toBeInTheDocument();
		const date = screen.getByLabelText("Valid from");
		expect(date).toHaveAttribute("readonly");
		expect(date).not.toBeDisabled();
		expect(date).toHaveValue("2026-06-01");
		await userEvent.type(date, "2");
		fireEvent.change(date, { target: { value: "2026-07-01" } });
		expect(onChange).not.toHaveBeenCalledWith("validFrom", expect.anything());
		expect(screen.getByRole("button", { name: "Save changes" })).toBeEnabled();
		expect(screen.queryByRole("button", { name: "Add profile" })).not.toBeInTheDocument();

		await userEvent.click(screen.getByRole("button", { name: "Cancel" }));
		expect(onCancel).toHaveBeenCalledOnce();
	});

	it("says it is reprocessing and disables the submit", () => {
		render(<HrZonesSectionView {...props({ reprocessing: true })} />);

		expect(screen.getByRole("status")).toHaveTextContent("Reprocessing activities…");
		expect(screen.getByRole("button", { name: "Add profile" })).toBeDisabled();
	});

	it("reports how many activities were rebuilt over a closed or an open range", () => {
		const { rerender } = render(<HrZonesSectionView {...props({ reprocessed: { activityRows: 3, range: { from: "2026-06-01", to: "2026-08-31" } } })} />);
		expect(screen.getByRole("status")).toHaveTextContent("Profile saved; reprocessed 3 activities from 2026-06-01 to 2026-08-31");

		rerender(<HrZonesSectionView {...props({ reprocessed: { activityRows: 1, range: { from: "2026-06-01", to: null } } })} />);
		expect(screen.getByRole("status")).toHaveTextContent("Profile saved; reprocessed 1 activity from 2026-06-01 onward");
	});

	it("offers Retry after a failed reprocess, disabled while it runs", async () => {
		const onRetry = vi.fn();
		const { rerender } = render(<HrZonesSectionView {...props({ reprocessFailure: "Boom", onRetry })} />);

		expect(screen.getByRole("alert")).toHaveTextContent("Profile saved; reprocess failed: Boom");
		await userEvent.click(screen.getByRole("button", { name: "Retry" }));
		expect(onRetry).toHaveBeenCalledOnce();

		rerender(<HrZonesSectionView {...props({ reprocessFailure: "Boom", reprocessing: true, onRetry })} />);
		expect(screen.getByRole("button", { name: "Retry" })).toBeDisabled();
	});
});
