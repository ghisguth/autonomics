import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import type { ActivityDetailDto } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { ActivityDrawerView } from "./ActivityDrawerView";

/** The value cell of a stat row, by the label of its `dt`. */
function stat(label: string): string {
	const term = screen.getByText(label, { selector: "dt" });
	return term.nextElementSibling?.textContent ?? "";
}

/** An invented run detail of the first fixture run; never local data. */
const runDetail: ActivityDetailDto = {
	activity: {
		activityId: 9001,
		date: "2026-08-22",
		startTimeLocal: "2026-08-22T06:30:00",
		kind: "run",
		typeKey: "running",
		workoutType: "longZ2",
		distanceM: 17520,
		durationS: 6073,
		movingS: 5900,
		avgPaceSPerKm: 346.6,
		elevationGainM: 85,
		avgHrBpm: 139,
		maxHrBpm: 161,
		avgPowerW: 255,
		avgRespiration: 31,
		aerobicTe: 3.2,
		anaerobicTe: 0.3,
		trainingLoad: 130.5,
		fastest1kS: 326,
		fastest5kS: 1730,
		wPerBpm: 1.83,
		decouplingPercent: 3,
		hrSource: "strap",
		z1Min: 12.1,
		z2Min: 30.2,
		z3Min: 12.5,
		z4Min: 0.4,
		z5Min: 0,
		sets: null,
		reps: null,
		tonnageKg: null,
		exercises: [],
	},
	workoutRule: "Long easy",
	workoutTypeOverridden: false,
	zoneProfile: { id: 2, validFrom: "2026-06-01", method: "hrr", maxHrBpm: 186, restingHrBpm: 48, z1Floor: 110, z2Floor: 128, z3Floor: 146, z4Floor: 160, z5Floor: 174, note: null },
	zones: [
		{ zone: 1, floorBpm: 110, ceilingBpm: 127, minutes: 12.1, percent: 22.5 },
		{ zone: 2, floorBpm: 128, ceilingBpm: 145, minutes: 30.2, percent: 56.2 },
		{ zone: 3, floorBpm: 146, ceilingBpm: 159, minutes: 12.5, percent: 23.3 },
		{ zone: 4, floorBpm: 160, ceilingBpm: 173, minutes: 0.4, percent: 0.7 },
		{ zone: 5, floorBpm: 174, ceilingBpm: null, minutes: 0, percent: null },
	],
	strengthExercises: null,
};

/** An invented strength detail of the first Full Body A fixture session; never local data. */
const strengthDetail: ActivityDetailDto = {
	...runDetail,
	activity: {
		...runDetail.activity,
		activityId: 7000,
		date: "2026-08-24",
		startTimeLocal: "2026-08-24T18:00:00",
		kind: "strength",
		typeKey: "strength_training",
		workoutType: null,
		distanceM: null,
		durationS: 3300,
		movingS: 1450,
		avgPaceSPerKm: null,
		elevationGainM: null,
		avgPowerW: null,
		avgRespiration: null,
		aerobicTe: 2.4,
		anaerobicTe: 1.4,
		trainingLoad: 60.2,
		fastest1kS: null,
		fastest5kS: null,
		wPerBpm: null,
		decouplingPercent: null,
		hrSource: "optical",
		z1Min: null,
		z2Min: null,
		z3Min: null,
		z4Min: null,
		z5Min: null,
		sets: 12,
		reps: 84,
		tonnageKg: 1992,
	},
	workoutRule: null,
	zoneProfile: null,
	zones: [],
	strengthExercises: [
		{
			exercise: "Goblet Squat",
			sets: [
				{ setNumber: 1, reps: 10, weightKg: 36, durationS: null, topSet: false },
				{ setNumber: 2, reps: 10, weightKg: 36, durationS: null, topSet: false },
				{ setNumber: 3, reps: 10, weightKg: 36, durationS: null, topSet: true },
			],
		},
		{ exercise: "Pull Up", sets: [{ setNumber: 1, reps: 6, weightKg: null, durationS: null, topSet: true }] },
	],
};

/** An invented swim detail of the first fixture swim; never local data. */
const swimDetail: ActivityDetailDto = {
	...runDetail,
	activity: {
		...runDetail.activity,
		activityId: 8100,
		date: "2026-09-05",
		startTimeLocal: "2026-09-05T07:15:00",
		kind: "swim",
		typeKey: "lap_swimming",
		workoutType: null,
		distanceM: 1520,
		durationS: 2700,
		movingS: null,
		avgPaceSPerKm: null,
		elevationGainM: null,
		avgHrBpm: 128,
		maxHrBpm: 171,
		avgPowerW: null,
		avgRespiration: null,
		aerobicTe: null,
		anaerobicTe: null,
		trainingLoad: null,
		fastest1kS: null,
		fastest5kS: null,
		wPerBpm: null,
		decouplingPercent: null,
		hrSource: "strap",
		z1Min: null,
		z2Min: null,
		z3Min: null,
		z4Min: null,
		z5Min: null,
		sets: null,
		reps: null,
		tonnageKg: null,
	},
	workoutRule: null,
	zoneProfile: null,
	zones: [],
	strengthExercises: null,
};

describe("ActivityDrawerView", () => {
	it("shows the run stats, the workout type label and the rule", () => {
		renderWithProviders(<ActivityDrawerView detail={runDetail} />);

		expect(stat("Distance")).toBe("17.52 km");
		expect(stat("Duration")).toBe("1:41:13");
		expect(stat("Avg pace")).toBe("5:47/km");
		expect(stat("Elevation")).toBe("85 m");
		expect(stat("Avg HR")).toBe("139 bpm");
		expect(stat("Max HR")).toBe("161 bpm");
		expect(stat("Aerobic TE")).toBe("3.2");
		expect(stat("Anaerobic TE")).toBe("0.3");
		expect(stat("Load")).toBe("130.5");
		expect(stat("HR source")).toBe("Strap");
		expect((screen.getByRole("combobox", { name: "Workout type" }) as HTMLSelectElement).value).toBe("longZ2");
		expect(stat("Rule")).toBe("Long easy");
		expect(screen.queryByText("Sets")).not.toBeInTheDocument();
	});

	it("edits a run's workout type from the select and resets an override", async () => {
		const user = userEvent.setup();
		const changed = vi.fn();
		const { unmount } = renderWithProviders(<ActivityDrawerView detail={runDetail} onWorkoutTypeChange={changed} saving={false} />);

		await user.selectOptions(screen.getByRole("combobox", { name: "Workout type" }), "threshold");
		expect(changed).toHaveBeenCalledWith("threshold");
		expect(changed).toHaveBeenCalledTimes(1);

		unmount();
		const reset = vi.fn();
		renderWithProviders(<ActivityDrawerView detail={{ ...runDetail, workoutTypeOverridden: true }} onWorkoutTypeChange={reset} saving={false} />);
		await user.click(screen.getByRole("button", { name: "Reset to automatic" }));
		expect(reset).toHaveBeenCalledWith(null);
	});

	it("shows the reset button only for an overridden run the drawer can reset", () => {
		const changed = vi.fn();
		const { unmount } = renderWithProviders(<ActivityDrawerView detail={{ ...runDetail, workoutTypeOverridden: true }} onWorkoutTypeChange={changed} saving={false} />);
		expect(screen.getByRole("button", { name: "Reset to automatic" })).toBeInTheDocument();
		unmount();

		renderWithProviders(<ActivityDrawerView detail={runDetail} onWorkoutTypeChange={changed} saving={false} />);
		expect(screen.queryByRole("button", { name: "Reset to automatic" })).not.toBeInTheDocument();
		unmount();

		renderWithProviders(<ActivityDrawerView detail={{ ...runDetail, workoutTypeOverridden: true }} saving={false} />);
		expect(screen.queryByRole("button", { name: "Reset to automatic" })).not.toBeInTheDocument();
	});

	it("disables the run's workout type control while saving", () => {
		const changed = vi.fn();
		renderWithProviders(<ActivityDrawerView detail={{ ...runDetail, workoutTypeOverridden: true }} onWorkoutTypeChange={changed} saving />);

		expect(screen.getByRole("combobox", { name: "Workout type" })).toBeDisabled();
		expect(screen.getByRole("button", { name: "Reset to automatic" })).toBeDisabled();
		expect(changed).not.toHaveBeenCalled();
	});

	it("disables workout type override controls with the offline title when offline", () => {
		renderWithProviders(<ActivityDrawerView detail={{ ...runDetail, workoutTypeOverridden: true }} onWorkoutTypeChange={vi.fn()} saving={false} offline />);

		const select = screen.getByRole("combobox", { name: "Workout type" });
		const reset = screen.getByRole("button", { name: "Reset to automatic" });
		expect(select).toBeDisabled();
		expect(select).toHaveAttribute("title", OFFLINE_TITLE);
		expect(reset).toBeDisabled();
		expect(reset).toHaveAttribute("title", OFFLINE_TITLE);
	});

	// passes-at-base: a non-run stays read-only, whatever the detail carries.
	it("keeps a non-run's workout type read-only", () => {
		renderWithProviders(<ActivityDrawerView detail={strengthDetail} onWorkoutTypeChange={vi.fn()} saving={false} />);

		expect(screen.queryByRole("combobox", { name: "Workout type" })).not.toBeInTheDocument();
		expect(screen.queryByText("Workout type", { selector: "dt" })).not.toBeInTheDocument();
	});

	it("shows the zone table against the profile in force and its raw validFrom", () => {
		renderWithProviders(<ActivityDrawerView detail={runDetail} />);

		const table = screen.getByRole("table", { name: "Zone minutes" });
		const rows = within(table).getAllByRole("row").slice(1);
		expect(
			rows.map((row) =>
				within(row)
					.getAllByRole("cell")
					.map((cell) => cell.textContent),
			),
		).toEqual([
			["1", "110-127", "12.1", "22.5%"],
			["2", "128-145", "30.2", "56.2%"],
			["3", "146-159", "12.5", "23.3%"],
			["4", "160-173", "0.4", "0.7%"],
			["5", "174+", "0.0", "—"],
		]);
		expect(screen.getByText("Profile from 2026-06-01")).toBeInTheDocument();
	});

	it("shows a dash with a reason when a zone percent is missing", () => {
		renderWithProviders(<ActivityDrawerView detail={runDetail} />);

		const missing = within(screen.getByRole("table", { name: "Zone minutes" }))
			.getAllByRole("cell")
			.at(-1);
		expect(missing?.querySelector('[title="Not recorded"]')).not.toBeNull();
	});

	it("shows the strength stats without the run rows and the rule when none matched", () => {
		renderWithProviders(<ActivityDrawerView detail={strengthDetail} />);

		expect(stat("Duration")).toBe("55:00");
		expect(stat("Sets")).toBe("12");
		expect(stat("Reps")).toBe("84");
		expect(stat("Tonnage")).toBe("1,992.0 kg");
		expect(stat("HR source")).toBe("Optical");
		expect(stat("Rule")).toBe("No rule matched");
		expect(screen.queryByText("Distance")).not.toBeInTheDocument();
		expect(screen.queryByText("Workout type")).not.toBeInTheDocument();
	});

	it("shows one table per exercise with the top set semibold, an icon and sr-only text, and BW for a null weight", () => {
		renderWithProviders(<ActivityDrawerView detail={strengthDetail} />);

		const squat = within(screen.getByRole("table", { name: "Goblet Squat sets" }));
		const top = squat.getAllByRole("row").at(-1) as HTMLElement;
		expect(top).toHaveClass("font-semibold");
		expect(top.querySelector("svg")).not.toBeNull();
		expect(within(top).getByText("Top set")).toBeInTheDocument();
		expect(top.querySelector(".text-muted")).not.toBeNull();
		expect(squat.getAllByRole("row").at(1)).not.toHaveClass("font-semibold");
		expect(
			squat
				.getAllByRole("row")
				.slice(1)
				.map((row) =>
					within(row)
						.getAllByRole("cell")
						.map((cell) => cell.textContent),
				),
		).toEqual([
			["1", "36.0", "10", "—"],
			["2", "36.0", "10", "—"],
			["Top set3", "36.0", "10", "—"],
		]);

		const pullUp = within(screen.getByRole("table", { name: "Pull Up sets" }));
		const weight = within(pullUp.getAllByRole("row").at(1) as HTMLElement).getAllByRole("cell")[1];
		expect(weight).toHaveTextContent("BW");
		expect(weight.querySelector(".text-muted")).not.toBeNull();
	});

	it("names the two no-data states of the strength sets", () => {
		const { unmount } = renderWithProviders(<ActivityDrawerView detail={{ ...strengthDetail, strengthExercises: null }} />);
		expect(screen.getByText("No per-set data: this session has no FIT file")).toBeInTheDocument();
		unmount();

		renderWithProviders(<ActivityDrawerView detail={{ ...strengthDetail, strengthExercises: [] }} />);
		expect(screen.getByText("The FIT file holds no working sets.")).toBeInTheDocument();
	});

	// passes-at-base: the hint still points to Settings for a non-strength kind with empty zones.
	it("points to Settings when the zones are empty", () => {
		renderWithProviders(<ActivityDrawerView detail={{ ...runDetail, zones: [] }} />);

		const hint = screen.getByText(/Zone minutes need an HR zone profile/);
		expect(hint.closest("p")).toHaveTextContent("Zone minutes need an HR zone profile for these dates. Add one in Settings, then reprocess the activities.");
		expect(within(hint.closest("p") as HTMLElement).getByRole("link", { name: "Settings" })).toHaveAttribute("href", "/settings");
	});

	it("hides the zone hint for a strength session, which never has zones", () => {
		renderWithProviders(<ActivityDrawerView detail={strengthDetail} />);

		expect(screen.queryByText(/Zone minutes need an HR zone profile/)).not.toBeInTheDocument();
		expect(screen.queryByRole("table", { name: "Zone minutes" })).not.toBeInTheDocument();
	});

	it("shows the swim's stored distance before the shared rows", () => {
		renderWithProviders(<ActivityDrawerView detail={swimDetail} />);

		expect(stat("Distance")).toBe("1.52 km");
		expect(stat("Duration")).toBe("45:00");
		expect(stat("Avg HR")).toBe("128 bpm");
		for (const label of ["Avg pace", "Elevation", "Sets", "Reps", "Tonnage"]) {
			expect(screen.queryByText(label, { selector: "dt" })).not.toBeInTheDocument();
		}
		// The hint hides for strength only: a swim with empty zones still points to Settings.
		expect(screen.getByText(/Zone minutes need an HR zone profile/)).toBeInTheDocument();
	});

	it("orders a run's rows Distance, Duration, Avg pace, Elevation", () => {
		renderWithProviders(<ActivityDrawerView detail={runDetail} />);

		const labels = screen
			.getAllByRole("term")
			.slice(0, 4)
			.map((term) => term.textContent);
		expect(labels).toEqual(["Distance", "Duration", "Avg pace", "Elevation"]);
	});

	it("shows an unknown workout type as it is stored", () => {
		renderWithProviders(<ActivityDrawerView detail={{ ...runDetail, activity: { ...runDetail.activity, workoutType: "tempo" } }} />);

		expect(stat("Workout type")).toBe("tempo");
	});
});
