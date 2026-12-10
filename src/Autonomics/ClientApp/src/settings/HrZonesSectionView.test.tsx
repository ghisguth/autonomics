import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import type { HrZoneProfileDto } from "../api/types";
import { emptyHrZoneValues } from "./hrZones";
import { HrZonesSectionView, type HrZonesSectionViewProps } from "./HrZonesSectionView";

const profile: HrZoneProfileDto = { id: 2, validFrom: "2026-06-01", method: "hrr", maxHrBpm: 190, restingHrBpm: 50, z1Floor: 100, z2Floor: 120, z3Floor: 140, z4Floor: 160, z5Floor: 175, note: null };

function props(overrides: Partial<HrZonesSectionViewProps> = {}): HrZonesSectionViewProps {
	return { profiles: [], values: emptyHrZoneValues, errors: {}, formError: null, saving: false, added: false, onChange: vi.fn(), onSubmit: vi.fn(), ...overrides };
}

describe("HrZonesSectionView", () => {
	it("explains an empty history", () => {
		render(<HrZonesSectionView {...props()} />);

		expect(screen.getByText(/activities have no HR zones until a profile is added and activities are reprocessed/)).toBeInTheDocument();
		expect(screen.queryByRole("table")).not.toBeInTheDocument();
	});

	it("lists the history with labelled methods, bpm floors and a dash for a missing note, with no edit controls", () => {
		render(<HrZonesSectionView {...props({ profiles: [profile, { ...profile, id: 1, validFrom: "2026-01-01", method: "percentMax", note: "Lab test" }] })} />);

		const rows = screen.getAllByRole("row");
		expect(rows).toHaveLength(3);
		expect(within(rows[1]).getByText("Heart rate reserve")).toBeInTheDocument();
		expect(within(rows[1]).getByText("175 bpm")).toBeInTheDocument();
		expect(within(rows[1]).getByText("—")).toBeInTheDocument();
		expect(within(rows[2]).getByText("Lab test")).toBeInTheDocument();
		expect(screen.queryByRole("button", { name: /edit|delete|remove/i })).not.toBeInTheDocument();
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
});
