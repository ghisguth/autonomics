import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useLocation } from "react-router";
import type { ActivityDetailDto } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { StrengthPage } from "./StrengthPage";
import { strength } from "./testFixtures";

const url = "/strength?from=2026-08-14&to=2026-11-18";
const requested = "/autonomics/api/strength?from=2026-08-14&to=2026-11-18";
const detailRequested = "/autonomics/api/activities/5001";

/** An invented strength detail for session 5001; never local data. */
const activityDetail: ActivityDetailDto = {
	activity: {
		activityId: 5001,
		date: "2026-10-05",
		startTimeLocal: "2026-10-05T18:00:00",
		kind: "strength",
		typeKey: "strength_training",
		workoutType: null,
		distanceM: null,
		durationS: 3480,
		movingS: 1470,
		avgPaceSPerKm: null,
		elevationGainM: null,
		avgHrBpm: 112,
		maxHrBpm: 148,
		avgPowerW: null,
		avgRespiration: null,
		aerobicTe: null,
		anaerobicTe: 1.4,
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
		sets: 18,
		reps: 164,
		tonnageKg: 5210.5,
		exercises: [],
	},
	workoutRule: null,
	zoneProfile: null,
	zones: [],
	strengthExercises: null,
};

/** The current location state as text, so a test can see the flag the page sets when it opens the drawer. */
function StateProbe() {
	const location = useLocation();
	return <p>state:{JSON.stringify(location.state ?? null)}</p>;
}

describe("StrengthPage", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => (String(input) === requested ? new Response(JSON.stringify(strength)) : new Response("", { status: 404 })));
	});
	afterEach(() => vi.restoreAllMocks());

	it("fetches the progression for the URL range and shows one section per routine in API order", async () => {
		renderWithProviders(<StrengthPage />, url);

		expect(screen.getByText("Loading the strength progression…")).toBeInTheDocument();
		expect(await screen.findByRole("group", { name: "Sets per week" })).toBeInTheDocument();
		expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual(["Full Body A 3 sessions", "Full Body B 1 session"]);
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual([requested]);
	});

	it("says why the progression is unavailable", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured.", status: 503 }), { status: 503 }));

		renderWithProviders(<StrengthPage />, url);

		expect(await screen.findByRole("alert")).toHaveTextContent("Strength progression unavailable: No database is configured.");
	});

	it("opens the activity drawer from a date button and fetches its detail", async () => {
		vi.mocked(fetch).mockImplementation(async (input) =>
			String(input) === requested ? new Response(JSON.stringify(strength)) : String(input) === detailRequested ? new Response(JSON.stringify(activityDetail)) : new Response("", { status: 404 }),
		);
		renderWithProviders(<StrengthPage />, url);
		await screen.findByRole("group", { name: "Sets per week" });

		const user = userEvent.setup();
		await user.click(screen.getAllByRole("button", { name: "Details for Oct 5" })[0]);

		expect(await screen.findByRole("dialog", { name: "Strength · Mon, Oct 5" })).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toContain(detailRequested);
	});

	it("opens the drawer with a location.state flag that says it was opened in the app", async () => {
		renderWithProviders(
			<>
				<StrengthPage />
				<StateProbe />
			</>,
			url,
		);
		await screen.findByRole("group", { name: "Sets per week" });

		const user = userEvent.setup();
		await user.click(screen.getAllByRole("button", { name: "Details for Oct 5" })[0]);

		expect(screen.getByText('state:{"activityOpened":true}')).toBeInTheDocument();
	});

	it("says so when the range has no session", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ ...strength, sessions: 0, spanDays: 0, sessionsPerWeek: null, totalTonnageKg: null, setsPerWeek: null, workMinutesPerWeek: null, routines: [] })));

		renderWithProviders(<StrengthPage />, url);

		expect(await screen.findByText("No strength sessions in this range")).toBeInTheDocument();
		expect(screen.queryByRole("heading", { level: 2 })).not.toBeInTheDocument();
	});
});
