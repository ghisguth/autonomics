import { QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { ReactElement } from "react";
import { MemoryRouter, useLocation, useNavigate, useSearchParams } from "react-router";
import { createQueryClient } from "../api/queries";
import type { ActivityDetailDto } from "../api/types";
import { TimeZoneContext } from "../dateRange/timeZone";
import { TEST_TIME_ZONE } from "../test/timeZone";
import { renderWithProviders } from "../test/renderWithProviders";
import { ActivityDrawer, withActivity, withoutActivity } from "./ActivityDrawer";

const detailUrl = "/autonomics/api/activities/7";

/** An invented run detail for activity 7, dated 2026-10-01; never local data. */
const activityDetail: ActivityDetailDto = {
	activity: {
		activityId: 7,
		date: "2026-10-01",
		startTimeLocal: "2026-10-01T06:30:00",
		kind: "run",
		typeKey: "running",
		workoutType: null,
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
	workoutRule: null,
	zoneProfile: null,
	zones: [],
	strengthExercises: null,
};

/** The current search as text, so a test can see what the drawer left behind. */
function UrlProbe() {
	const [params] = useSearchParams();
	return <p>search:{params.toString()}</p>;
}

function BackButton() {
	const navigate = useNavigate();
	return (
		<button type="button" onClick={() => navigate(-1)}>
			Back
		</button>
	);
}

function ForwardButton() {
	const navigate = useNavigate();
	return (
		<button type="button" onClick={() => navigate(1)}>
			Forward
		</button>
	);
}

/** The current pathname as text, so a test can see which page Back landed on. */
function PathProbe() {
	const location = useLocation();
	return <p>path:{location.pathname}</p>;
}

/** Renders under the app's providers with a router whose history is `entries` (the last one is the current one); an entry may carry `state`, as `setParams` does. */
function renderAt(entries: (string | { pathname: string; search?: string; state?: unknown })[], ui: ReactElement) {
	return render(
		<QueryClientProvider client={createQueryClient(false)}>
			<TimeZoneContext.Provider value={TEST_TIME_ZONE}>
				<MemoryRouter initialEntries={entries}>{ui}</MemoryRouter>
			</TimeZoneContext.Provider>
		</QueryClientProvider>,
	);
}

describe("ActivityDrawer", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => (String(input) === detailUrl ? new Response(JSON.stringify(activityDetail)) : new Response("", { status: 404 })));
	});
	afterEach(() => vi.restoreAllMocks());

	it("opens the dialog and fetches the detail at /runs?activity=7", async () => {
		renderWithProviders(<ActivityDrawer />, "/runs?activity=7");

		expect(screen.getByRole("dialog")).toBeInTheDocument();
		expect(screen.getByText("Loading the activity…")).toBeInTheDocument();
		expect(await screen.findByRole("dialog", { name: "Run · Thu, Oct 1" })).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toContain(detailUrl);
	});

	it("closes by replacing the history entry, so one back does not reopen it", async () => {
		renderAt(
			["/runs", "/runs?activity=7"],
			<>
				<ActivityDrawer />
				<UrlProbe />
				<BackButton />
			</>,
		);
		const user = userEvent.setup();

		await user.click(screen.getByRole("button", { name: "Close dialog" }));

		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
		expect(screen.getByText(/^search:/)).not.toHaveTextContent("activity");
		await user.click(screen.getByRole("button", { name: "Back" }));
		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
	});

	it("closes an in-app-opened drawer by popping its entry, so Forward reopens it", async () => {
		renderAt(
			["/runs", { pathname: "/runs", search: "?activity=7", state: { activityOpened: true } }],
			<>
				<ActivityDrawer />
				<UrlProbe />
				<ForwardButton />
			</>,
		);
		const user = userEvent.setup();

		await user.click(screen.getByRole("button", { name: "Close dialog" }));

		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
		expect(screen.getByText(/^search:/)).not.toHaveTextContent("activity");
		await user.click(screen.getByRole("button", { name: "Forward" }));
		expect(await screen.findByRole("dialog", { name: "Run · Thu, Oct 1" })).toBeInTheDocument();
	});

	// passes-at-base: a deep-linked drawer's close replaces, so Back lands on the runs page, never the page before the open.
	it("closes a deep-linked drawer by replacing its entry, so Back lands on the runs page", async () => {
		renderAt(
			["/summary", "/runs", "/runs?activity=7"],
			<>
				<ActivityDrawer />
				<PathProbe />
				<BackButton />
			</>,
		);
		const user = userEvent.setup();

		await user.click(screen.getByRole("button", { name: "Close dialog" }));

		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
		await user.click(screen.getByRole("button", { name: "Back" }));
		expect(screen.getByText("path:/runs")).toBeInTheDocument();
	});

	it("stays closed and unfetched at /runs without the parameter", () => {
		renderWithProviders(<ActivityDrawer />, "/runs");

		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
		expect(fetch).not.toHaveBeenCalled();
	});

	it("stays closed on a non-numeric activity parameter", () => {
		renderWithProviders(<ActivityDrawer />, "/runs?activity=abc");

		expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
		expect(fetch).not.toHaveBeenCalled();
	});

	it("sets and removes only the activity parameter", () => {
		const params = new URLSearchParams("from=2026-08-14&to=2026-11-18");

		const opened = withActivity(params, 7);
		expect(opened.get("activity")).toBe("7");
		expect(opened.get("from")).toBe("2026-08-14");
		expect(opened.get("to")).toBe("2026-11-18");
		expect(withoutActivity(opened).toString()).toBe("from=2026-08-14&to=2026-11-18");
	});
});
