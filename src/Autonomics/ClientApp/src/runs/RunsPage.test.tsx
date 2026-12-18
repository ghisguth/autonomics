import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useLocation } from "react-router";
import type { ActivityDetailDto } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { RunsPage } from "./RunsPage";
import { comparisons, group, session } from "./testFixtures";

const url = "/runs?from=2026-08-14&to=2026-11-18";
const requested = "/autonomics/api/runs/comparisons?from=2026-08-14&to=2026-11-18";
const detailRequested = "/autonomics/api/activities/1001";

/** An invented run detail for session 1001; never local data. */
const activityDetail: ActivityDetailDto = {
	activity: {
		activityId: 1001,
		date: "2026-09-05",
		startTimeLocal: "2026-09-05T06:30:00",
		kind: "run",
		typeKey: "running",
		workoutType: "threshold",
		distanceM: 8040,
		durationS: 2415,
		movingS: null,
		avgPaceSPerKm: 300,
		elevationGainM: 40,
		avgHrBpm: 152,
		maxHrBpm: 181,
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
		exercises: [],
	},
	workoutRule: "Threshold",
	workoutTypeOverridden: false,
	zoneProfile: null,
	zones: [],
	strengthExercises: null,
};

/** The current location state as text, so a test can see the flag the page sets when it opens the drawer. */
function StateProbe() {
	const location = useLocation();
	return <p>state:{JSON.stringify(location.state ?? null)}</p>;
}

describe("RunsPage", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => (String(input) === requested ? new Response(JSON.stringify(comparisons)) : new Response("", { status: 404 })));
	});
	afterEach(() => vi.restoreAllMocks());

	it("fetches the comparisons for the URL range and shows one section per workout type in API order", async () => {
		renderWithProviders(<RunsPage />, url);

		expect(screen.getByText("Loading the run comparisons…")).toBeInTheDocument();
		expect(await screen.findByText("5 runs in 2 comparisons")).toBeInTheDocument();
		expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual(["Threshold 4 sessions · no rule matched", "Long run Z2 1 session · no rule matched"]);
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual([requested]);
	});

	it("says why the comparisons are unavailable", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured.", status: 503 }), { status: 503 }));

		renderWithProviders(<RunsPage />, url);

		expect(await screen.findByRole("alert")).toHaveTextContent("Run comparisons unavailable: No database is configured.");
	});

	it("says so when the range has no runs", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ ...comparisons, totalRuns: 0, groups: [] })));

		renderWithProviders(<RunsPage />, url);

		expect(await screen.findByText("No runs in this range")).toBeInTheDocument();
		expect(screen.queryByRole("heading", { level: 2 })).not.toBeInTheDocument();
	});

	it("shows a strip of pills in API order with counts and verdicts that scroll to their section", async () => {
		renderWithProviders(<RunsPage />, url);
		await screen.findByText("5 runs in 2 comparisons");

		const strip = screen.getByRole("navigation", { name: "Run groups" });
		const pills = within(strip).getAllByRole("button");
		expect(pills.map((pill) => pill.textContent)).toEqual(["Improving Threshold 4 runs", "Not enough data Long run Z2 1 run"]);
		expect(within(strip).getByRole("button", { name: /^Improving Threshold 4 runs$/ })).toBeInTheDocument();
		expect(pills[0].querySelector(".text-good > .bg-current")).not.toBeNull();

		// Class only: jsdom has no layout. A positioned pill keeps its sr-only verdict inside the scroller, so a phone page never widens.
		for (const pill of pills) {
			expect(pill).toHaveClass("relative");
		}

		const section = document.getElementById("runs-threshold") as HTMLElement;
		expect(section).toBe(screen.getByRole("heading", { name: /^Threshold/ }).closest("section"));
		await userEvent.click(pills[0]);

		const scroll = vi.mocked(Element.prototype.scrollIntoView);
		expect(scroll).toHaveBeenLastCalledWith({ block: "start" });
		expect(scroll.mock.contexts.at(-1)).toBe(section);
	});

	it("gives a routed long Z2 group its own pill, its own section and its own section id", async () => {
		const routed = {
			...comparisons,
			totalRuns: 6,
			groups: [
				...comparisons.groups,
				group({ workoutType: "longZ2", route: "River bend", basis: "steadyState", sessions: [session({ activityId: 3002, date: "2026-10-12" })], deltas: null, verdict: "insufficientData", verdictSummary: null }),
			],
		};
		vi.mocked(fetch).mockImplementation(async (input) => (String(input) === requested ? new Response(JSON.stringify(routed)) : new Response("", { status: 404 })));

		renderWithProviders(<RunsPage />, url);

		expect(await screen.findByText("6 runs in 3 comparisons")).toBeInTheDocument();
		const strip = screen.getByRole("navigation", { name: "Run groups" });
		const routedPill = within(strip).getByRole("button", { name: /Long run Z2 · River bend 1 run/ });
		expect(routedPill).toBeInTheDocument();
		expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toContain("Long run Z2 — River bend 1 session · no rule matched");
		expect(document.getElementById("runs-longZ2")).not.toBeNull();
		expect(document.getElementById("runs-longZ2-river-bend-2")).not.toBeNull();

		const user = userEvent.setup();
		await user.click(routedPill);
		const scroll = vi.mocked(Element.prototype.scrollIntoView);
		expect(scroll).toHaveBeenLastCalledWith({ block: "start" });
		expect(scroll.mock.contexts.at(-1)).toBe(document.getElementById("runs-longZ2-river-bend-2"));
	});

	it("keeps two routes whose slugs collide in separate sections", async () => {
		const colliding = {
			...comparisons,
			groups: [
				...comparisons.groups,
				group({ workoutType: "longZ2", route: "Hills", basis: "steadyState", sessions: [session({ activityId: 3002, date: "2026-10-12" })], deltas: null, verdict: "insufficientData", verdictSummary: null }),
				group({ workoutType: "longZ2", route: "hills", basis: "steadyState", sessions: [session({ activityId: 3003, date: "2026-10-14" })], deltas: null, verdict: "insufficientData", verdictSummary: null }),
			],
		};
		vi.mocked(fetch).mockImplementation(async (input) => (String(input) === requested ? new Response(JSON.stringify(colliding)) : new Response("", { status: 404 })));

		renderWithProviders(<RunsPage />, url);

		await screen.findByText("5 runs in 4 comparisons");
		expect(document.getElementById("runs-longZ2-hills-2")).not.toBeNull();
		expect(document.getElementById("runs-longZ2-hills-3")).not.toBeNull();
	});

	it("opens the activity drawer from a date button and fetches its detail", async () => {
		vi.mocked(fetch).mockImplementation(async (input) =>
			String(input) === requested ? new Response(JSON.stringify(comparisons)) : String(input) === detailRequested ? new Response(JSON.stringify(activityDetail)) : new Response("", { status: 404 }),
		);
		renderWithProviders(<RunsPage />, url);
		await screen.findByText("5 runs in 2 comparisons");

		const user = userEvent.setup();
		await user.click(screen.getByRole("button", { name: "Details for Sep 5" }));

		expect(await screen.findByRole("dialog", { name: "Run · Sat, Sep 5" })).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toContain(detailRequested);
	});

	it("opens the drawer with a location.state flag that says it was opened in the app", async () => {
		renderWithProviders(
			<>
				<RunsPage />
				<StateProbe />
			</>,
			url,
		);
		await screen.findByText("5 runs in 2 comparisons");

		const user = userEvent.setup();
		await user.click(screen.getByRole("button", { name: "Details for Sep 5" }));

		expect(screen.getByText('state:{"activityOpened":true}')).toBeInTheDocument();
	});

	it("shows no strip in the error and empty states", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ ...comparisons, totalRuns: 0, groups: [] })));

		renderWithProviders(<RunsPage />, url);

		await screen.findByText("No runs in this range");
		expect(screen.queryByRole("navigation", { name: "Run groups" })).not.toBeInTheDocument();
	});
});
