import { QueryObserver } from "@tanstack/react-query";
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { activityResources, bodyGoalQuery, createQueryClient, queryKeys } from "../api/queries";
import type { HrZoneProfileDto, RunClassificationRule, RunRouteRule, SettingsDto } from "../api/types";
import { bodyGoal } from "../body/testFixtures";
import { todayIn } from "../dateRange/range";
import { renderWithProviders } from "../test/renderWithProviders";
import { TEST_TIME_ZONE } from "../test/timeZone";
import { greenDay, throttleSettings } from "../throttle/testFixtures";
import { toRequest, toValues } from "./form";
import { SettingsPage } from "./SettingsPage";

const rule: RunClassificationRule = {
	name: "Easy run",
	workoutType: "baseRecovery",
	typeKeys: ["running"],
	minDistanceM: 3000,
	maxDistanceM: null,
	minDurationS: null,
	maxDurationS: null,
	minElevationGainMPerKm: null,
	maxElevationGainMPerKm: null,
	zone: 2,
	minZoneS: 600,
	structuredWorkout: null,
	namePattern: null,
};

const loaded: SettingsDto = {
	throttle: throttleSettings,
	runClassification: { cadenceLockHrBpm: 162, cadenceLockPaceSPerKm: 390, z2MaxAvgHrBpm: 130, z2MaxZ4Min: 5, rules: [rule], routes: [] },
	targets: { weightMinKg: 70.5, weightMaxKg: 78, leanMassFloorKg: null, plannedQualityRunsPerWeek: 1, plannedLongRunsPerWeek: 1, plannedStrengthSessionsMin: 2, plannedStrengthSessionsPerWeek: 3 },
	strength: { exercises: [] },
	trainingCalendar: { blocks: [] },
	updatedAt: "2026-12-01T10:00:00Z",
};

const profile: HrZoneProfileDto = { id: 1, validFrom: "2026-01-01", method: "percentMax", maxHrBpm: 190, restingHrBpm: 50, z1Floor: 95, z2Floor: 114, z3Floor: 133, z4Floor: 152, z5Floor: 171, note: null };

const second: RunClassificationRule = { ...rule, name: "Hill run", workoutType: "trail", typeKeys: [] };
const river: RunRouteRule = { name: "River bend", namePattern: "(?i)\\briver\\b", minElevationGainM: 0, maxElevationGainM: 50 };
const withRiver: SettingsDto = { ...loaded, runClassification: { ...loaded.runClassification, routes: [river] } };
const withStrength: SettingsDto = { ...loaded, strength: { exercises: [{ exercise: "Leg Press", minReps: 8, maxReps: 12, incrementKg: 2.5 }] } };
const springBlock = { name: "Spring base", startDate: "2026-03-02", endDate: "2026-04-26", retestDate: null, waveWeeks: null };
const withBlock: SettingsDto = { ...loaded, trainingCalendar: { blocks: [springBlock] } };
const twoRules: SettingsDto = { ...loaded, runClassification: { cadenceLockHrBpm: 162, cadenceLockPaceSPerKm: 390, z2MaxAvgHrBpm: 130, z2MaxZ4Min: 5, rules: [rule, second], routes: [] } };

function read(input: RequestInfo | URL, body: SettingsDto = loaded): Response {
	return new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [profile] : body));
}

function posts(path: string): RequestInit[] {
	return vi
		.mocked(fetch)
		.mock.calls.filter((call) => call[1]?.method === "POST" && String(call[0]).endsWith(path))
		.map((call) => call[1] ?? {});
}

function puts(): RequestInit[] {
	return vi
		.mocked(fetch)
		.mock.calls.filter((call) => call[1]?.method === "PUT")
		.map((call) => call[1] ?? {});
}

function hrZonePuts(): [string, RequestInit][] {
	return vi
		.mocked(fetch)
		.mock.calls.filter((call) => call[1]?.method === "PUT" && String(call[0]).includes("/settings/hr-zones/"))
		.map((call) => [String(call[0]), call[1] ?? {}]);
}

function hrZoneDeletes(): string[] {
	return vi
		.mocked(fetch)
		.mock.calls.filter((call) => call[1]?.method === "DELETE" && String(call[0]).includes("/settings/hr-zones/"))
		.map((call) => String(call[0]));
}

function reprocessBodies(): unknown[] {
	return vi
		.mocked(fetch)
		.mock.calls.filter((call) => call[1]?.method === "POST" && String(call[0]).endsWith("/reprocess"))
		.map((call) => JSON.parse(call[1]?.body as string));
}

function settingsGets(): number {
	return vi.mocked(fetch).mock.calls.filter((call) => !call[1]?.method && String(call[0]).endsWith("/settings")).length;
}

function hrZoneGets(): number {
	return vi.mocked(fetch).mock.calls.filter((call) => !call[1]?.method && String(call[0]).endsWith("/settings/hr-zones")).length;
}

function putBody(): unknown {
	return JSON.parse(puts()[0].body as string);
}

describe("SettingsPage", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input, init) => {
			if (init?.method === "PUT") {
				return String(input).includes("/hr-zones/") ? new Response(JSON.stringify({ ...JSON.parse(init.body as string), id: 1 })) : new Response(init.body as string);
			}

			if (init?.method === "POST") {
				return String(input).endsWith("/reprocess") ? new Response(JSON.stringify({ from: null, to: null, dailyWellnessRows: 0, bodyMeasurementRows: 0, activityRows: 42 })) : new Response(init.body as string, { status: 201 });
			}

			return read(input);
		});
	});
	afterEach(() => vi.restoreAllMocks());

	async function open() {
		const client = createQueryClient(false);
		client.setQueryData(["throttle"], greenDay);
		client.setQueryData(["throttle", "history", "2026-11-10", "2026-12-09"], [greenDay]);
		const user = userEvent.setup();
		renderWithProviders(<SettingsPage />, "/settings", client);
		await screen.findByLabelText("Baseline window (days)");
		return { client, user };
	}

	it("shows every throttle setting and target in a labelled number input, no Save bar while pristine", async () => {
		await open();

		expect(screen.getByRole("group", { name: "Readiness Throttle" })).toBeInTheDocument();
		expect(screen.getByRole("group", { name: "Personal targets" })).toBeInTheDocument();
		expect(screen.getByLabelText("Baseline window (days)")).toHaveValue(60);
		expect(screen.getByLabelText("Baseline window (days)")).toHaveAttribute("step", "1");
		expect(screen.getByLabelText("HRV threshold (SD below baseline)")).toHaveAttribute("step", "any");
		expect(screen.getByLabelText("Short night under (hours)")).toHaveValue(5);
		expect(screen.getByLabelText("Short night under (hours)")).toHaveAttribute("step", "any");
		expect(screen.getByLabelText("Short-sleep window (nights)")).toHaveValue(2);
		expect(screen.getByLabelText("Short-sleep window (nights)")).toHaveAttribute("step", "1");
		expect(screen.getByLabelText("HRV falling window (days)")).toHaveValue(5);
		expect(screen.getByLabelText("HRV falling window (days)")).toHaveAttribute("step", "1");
		expect(screen.getByLabelText("HRV falling drop (SD below baseline)")).toHaveValue(0.5);
		expect(screen.getByLabelText("HRV falling drop (SD below baseline)")).toHaveAttribute("step", "any");
		expect(screen.getByLabelText("HRV interval floor (ms)")).toHaveValue(null);
		expect(screen.getByLabelText("HRV interval floor (ms)")).toHaveAttribute("step", "any");
		expect(screen.getByLabelText("Weight band low (kg)")).toHaveValue(70.5);
		expect(screen.getByLabelText("Lean mass floor (kg)")).toHaveValue(null);
		expect(within(screen.getByRole("group", { name: "Readiness Throttle" })).getAllByRole("spinbutton")).toHaveLength(17);
		expect(within(screen.getByRole("group", { name: "Personal targets" })).getAllByRole("spinbutton")).toHaveLength(3);
		expect(screen.queryByRole("region", { name: "Unsaved changes" })).not.toBeInTheDocument();
		expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
	});

	it("shows the Save bar after the last card once something changes, and Discard restores the values", async () => {
		const { user } = await open();

		await user.clear(screen.getByLabelText("Baseline window (days)"));
		await user.type(screen.getByLabelText("Baseline window (days)"), "90");
		const bar = screen.getByRole("region", { name: "Unsaved changes" });

		expect(bar.compareDocumentPosition(screen.getByRole("region", { name: "System status" })) & Node.DOCUMENT_POSITION_PRECEDING).toBeTruthy();
		expect(bar.parentElement?.lastElementChild).toBe(bar);
		await user.click(within(bar).getByRole("button", { name: "Discard" }));

		expect(screen.getByLabelText("Baseline window (days)")).toHaveValue(60);
		expect(screen.queryByRole("region", { name: "Unsaved changes" })).not.toBeInTheDocument();
		expect(puts()).toHaveLength(0);
	});

	it("saves the loaded settings with only throttle and targets replaced, then refreshes the throttle", async () => {
		const { client, user } = await open();

		await user.clear(screen.getByLabelText("Baseline window (days)"));
		await user.type(screen.getByLabelText("Baseline window (days)"), "90");
		await user.clear(screen.getByLabelText("Weight band low (kg)"));
		await user.clear(screen.getByLabelText("HRV threshold (SD below baseline)"));
		await user.type(screen.getByLabelText("HRV threshold (SD below baseline)"), "1.5");
		await user.type(screen.getByLabelText("Lean mass floor (kg)"), "55.5");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect(puts()).toHaveLength(1);
		expect(puts()[0].headers).toMatchObject({ "Content-Type": "application/json" });
		expect(vi.mocked(fetch).mock.calls.find((call) => call[1]?.method === "PUT")?.[0]).toBe("/autonomics/api/settings");
		expect(putBody()).toEqual({
			...loaded,
			throttle: { ...throttleSettings, baselineDays: 90, hrvSdMultiplier: 1.5 },
			targets: { weightMinKg: null, weightMaxKg: 78, leanMassFloorKg: 55.5, plannedQualityRunsPerWeek: 1, plannedLongRunsPerWeek: 1, plannedStrengthSessionsMin: 2, plannedStrengthSessionsPerWeek: 3 },
		});
		expect((putBody() as SettingsDto).runClassification).toEqual({ cadenceLockHrBpm: 162, cadenceLockPaceSPerKm: 390, z2MaxAvgHrBpm: 130, z2MaxZ4Min: 5, rules: [rule], routes: [] });
		expect(client.getQueryState(["throttle"])?.isInvalidated).toBe(true);
		expect(client.getQueryState(["throttle", "history", "2026-11-10", "2026-12-09"])?.isInvalidated).toBe(true);
		expect(client.getQueryData<SettingsDto>(["settings"])?.throttle.baselineDays).toBe(90);
		expect(screen.queryByRole("region", { name: "Unsaved changes" })).not.toBeInTheDocument();
	});

	it("shows the cadence-lock thresholds and saves changed ones with the rules intact", async () => {
		const { user } = await open();
		expect(screen.getByLabelText("Cadence-lock heart rate (bpm)")).toHaveValue(162);
		expect(screen.getByLabelText("Cadence-lock pace (s/km)")).toHaveValue(390);
		await user.clear(screen.getByLabelText("Cadence-lock heart rate (bpm)"));
		await user.type(screen.getByLabelText("Cadence-lock heart rate (bpm)"), "170");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect((putBody() as SettingsDto).runClassification).toEqual({ cadenceLockHrBpm: 170, cadenceLockPaceSPerKm: 390, z2MaxAvgHrBpm: 130, z2MaxZ4Min: 5, rules: [rule], routes: [] });
		expect(await screen.findByText("Activities reprocessed with the new rules")).toBeInTheDocument();
	});

	it("shows the planned-Z2 ceilings, saves changed ones without a reprocess, and invalidates the Runs queries", async () => {
		const { client, user } = await open();
		client.setQueryData(["runs", "comparisons", "2026-11-10", "2026-12-09"], {});
		expect(screen.getByRole("group", { name: "Planned Z2" })).toBeInTheDocument();
		expect(screen.getByLabelText("Planned Z2 heart rate ceiling (bpm)")).toHaveValue(130);
		expect(screen.getByLabelText("Planned Z2 heart rate ceiling (bpm)")).toHaveAttribute("step", "1");
		expect(screen.getByLabelText("Planned Z2 Z4 limit (min)")).toHaveValue(5);
		expect(screen.getByLabelText("Planned Z2 Z4 limit (min)")).toHaveAttribute("step", "any");
		await user.clear(screen.getByLabelText("Planned Z2 heart rate ceiling (bpm)"));
		await user.type(screen.getByLabelText("Planned Z2 heart rate ceiling (bpm)"), "125");
		await user.clear(screen.getByLabelText("Planned Z2 Z4 limit (min)"));
		await user.type(screen.getByLabelText("Planned Z2 Z4 limit (min)"), "3.5");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect((putBody() as SettingsDto).runClassification).toEqual({ cadenceLockHrBpm: 162, cadenceLockPaceSPerKm: 390, z2MaxAvgHrBpm: 125, z2MaxZ4Min: 3.5, rules: [rule], routes: [] });
		expect(screen.queryByText("Activities reprocessed with the new rules")).not.toBeInTheDocument();
		expect(reprocessBodies()).toHaveLength(0);
		expect(client.getQueryState(["runs", "comparisons", "2026-11-10", "2026-12-09"])?.isInvalidated).toBe(true);
	});

	it("shows the long-run routes, saves an edited route with the rest and never reprocesses for it", async () => {
		const { client, user } = await open();
		client.setQueryData(queryKeys.settings(), withRiver);
		client.setQueryData(["runs", "comparisons", "2026-11-10", "2026-12-09"], {});
		expect(await screen.findByText("(?i)\\briver\\b · 0–50 m")).toBeInTheDocument();
		await user.click(screen.getByRole("button", { name: "Edit route 1" }));
		await user.clear(screen.getByLabelText("Name (route 1)"));
		await user.type(screen.getByLabelText("Name (route 1)"), "Hill loop");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect((putBody() as SettingsDto).runClassification).toEqual({ ...loaded.runClassification, rules: [rule], routes: [{ ...river, name: "Hill loop" }] });
		expect(reprocessBodies()).toHaveLength(0);
		expect(screen.queryByText("Activities reprocessed with the new rules")).not.toBeInTheDocument();
		expect(client.getQueryState(["runs", "comparisons", "2026-11-10", "2026-12-09"])?.isInvalidated).toBe(true);
	});

	it("shows a route 400 on the route input it names", async () => {
		const { client, user } = await open();
		client.setQueryData(queryKeys.settings(), withRiver);
		vi.mocked(fetch).mockImplementation(async (input, init) =>
			init?.method === "PUT" ? new Response(JSON.stringify({ title: "Invalid", errors: { "runClassification.routes[0].namePattern": ["Is not a valid regular expression."] } }), { status: 400 }) : read(input),
		);
		await screen.findByText("(?i)\\briver\\b · 0–50 m");
		await user.click(screen.getByRole("button", { name: "Edit route 1" }));
		await user.type(screen.getByLabelText("Name (route 1)"), "!");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(screen.getByLabelText("Name pattern (route 1)")).toHaveAccessibleDescription(/Is not a valid regular expression\./);
		expect(puts()).toHaveLength(1);
	});

	it("keeps the stored routes when a save does not touch them", async () => {
		const { client, user } = await open();
		client.setQueryData(queryKeys.settings(), withRiver);
		await screen.findByText("(?i)\\briver\\b · 0–50 m");
		await user.clear(screen.getByLabelText("Baseline window (days)"));
		await user.type(screen.getByLabelText("Baseline window (days)"), "90");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect((putBody() as SettingsDto).runClassification).toEqual({ ...loaded.runClassification, rules: [rule], routes: [river] });
	});

	it("refuses an empty or fractional planned-Z2 ceiling and sends nothing", async () => {
		const { user } = await open();
		await user.clear(screen.getByLabelText("Planned Z2 heart rate ceiling (bpm)"));
		await user.click(screen.getByRole("button", { name: "Save" }));
		expect(await screen.findByText("Required")).toBeInTheDocument();
		expect(puts()).toHaveLength(0);

		await user.type(screen.getByLabelText("Planned Z2 heart rate ceiling (bpm)"), "12.5");
		await user.click(screen.getByRole("button", { name: "Save" }));
		expect(await screen.findByText("Enter a whole number")).toBeInTheDocument();
		expect(puts()).toHaveLength(0);

		// A number input never holds "1e999", but toRequest must still refuse the non-finite value it would receive.
		const request = toRequest(loaded, { ...toValues(loaded), "runClassification.z2MaxZ4Min": "1e999" });
		expect("errors" in request && request.errors["runClassification.z2MaxZ4Min"]).toBe("Enter a number");
	});

	it("refuses an empty or fractional weekly-template count and sends nothing", async () => {
		const { user } = await open();

		await user.clear(screen.getByLabelText("Planned strength sessions /wk"));
		await user.click(screen.getByRole("button", { name: "Save" }));
		expect(screen.getByLabelText("Planned strength sessions /wk")).toHaveAccessibleDescription(/Required/);
		await user.type(screen.getByLabelText("Planned strength sessions /wk"), "12.5");
		await user.click(screen.getByRole("button", { name: "Save" }));
		expect(await screen.findByText("Enter a whole number")).toBeInTheDocument();
		expect(puts()).toHaveLength(0);
	});

	it("refuses an empty or fractional cadence-lock threshold and sends nothing", async () => {
		const { user } = await open();
		await user.clear(screen.getByLabelText("Cadence-lock heart rate (bpm)"));
		await user.click(screen.getByRole("button", { name: "Save" }));
		expect(await screen.findByText("Required")).toBeInTheDocument();
		expect(puts()).toHaveLength(0);

		await user.type(screen.getByLabelText("Cadence-lock heart rate (bpm)"), "162.5");
		await user.click(screen.getByRole("button", { name: "Save" }));
		expect(await screen.findByText("Enter a whole number")).toBeInTheDocument();
		expect(puts()).toHaveLength(0);
	});

	it("invalidates the strength and weekly queries after a save that changed the weekly template, without a reprocess", async () => {
		const { client, user } = await open();
		client.setQueryData(["strength", "2026-11-10", "2026-12-09"], {});
		client.setQueryData(["weekly", "2026-11-10", "2026-12-09"], {});

		await user.clear(screen.getByLabelText("Planned strength sessions /wk"));
		await user.type(screen.getByLabelText("Planned strength sessions /wk"), "4");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect((putBody() as SettingsDto).targets.plannedStrengthSessionsPerWeek).toBe(4);
		expect(reprocessBodies()).toHaveLength(0);
		expect(client.getQueryState(["strength", "2026-11-10", "2026-12-09"])?.isInvalidated).toBe(true);
		expect(client.getQueryState(["weekly", "2026-11-10", "2026-12-09"])?.isInvalidated).toBe(true);
	});

	it("invalidates cached body-goal queries for today and another date after a save that changed the targets", async () => {
		const { client, user } = await open();
		const today = todayIn(new Date(), TEST_TIME_ZONE);
		const otherDate = today === "2026-01-15" ? "2026-01-14" : "2026-01-15";
		client.setQueryData(queryKeys.bodyGoal(today), bodyGoal);
		client.setQueryData(queryKeys.bodyGoal(otherDate), bodyGoal);

		await user.clear(screen.getByLabelText("Lean mass floor (kg)"));
		await user.type(screen.getByLabelText("Lean mass floor (kg)"), "56.5");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect(client.getQueryState(queryKeys.bodyGoal(today))?.isInvalidated).toBe(true);
		expect(client.getQueryState(queryKeys.bodyGoal(otherDate))?.isInvalidated).toBe(true);
	});

	it("refetches an observed body-goal query cached under another date after saving settings", async () => {
		const { client, user } = await open();
		const today = todayIn(new Date(), TEST_TIME_ZONE);
		const otherDate = today === "2026-01-15" ? "2026-01-14" : "2026-01-15";
		client.setQueryData(queryKeys.bodyGoal(otherDate), bodyGoal);
		const observer = new QueryObserver(client, bodyGoalQuery(otherDate));
		const unsubscribe = observer.subscribe(() => {});
		try {
			const bodyGoalGets = () => vi.mocked(fetch).mock.calls.filter((call) => !call[1]?.method && String(call[0]).includes("/api/body/goal"));
			expect(bodyGoalGets()).toHaveLength(0);

			await user.clear(screen.getByLabelText("Lean mass floor (kg)"));
			await user.type(screen.getByLabelText("Lean mass floor (kg)"), "56.5");
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
			await waitFor(() => expect(bodyGoalGets().map((call) => String(call[0]))).toEqual([`/autonomics/api/body/goal?date=${otherDate}`]));
		} finally {
			unsubscribe();
		}
	});

	it("invalidates body goals through queryKeys.bodyGoals()", async () => {
		const { client, user } = await open();
		const invalidate = vi.spyOn(client, "invalidateQueries");

		await user.clear(screen.getByLabelText("Lean mass floor (kg)"));
		await user.type(screen.getByLabelText("Lean mass floor (kg)"), "56.5");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect(invalidate).toHaveBeenCalledWith({ queryKey: queryKeys.bodyGoals() });
	});

	it("shows a loaded baselineGapDays of 0 and saves the edited value", async () => {
		const zeroGap: SettingsDto = { ...loaded, throttle: { ...throttleSettings, baselineGapDays: 0 } };
		vi.mocked(fetch).mockImplementation(async (input, init) => (init?.method === "PUT" ? new Response(init.body as string) : read(input, zeroGap)));
		const { user } = await open();

		expect(screen.getByLabelText("Baseline gap (days)")).toHaveValue(0);
		await user.clear(screen.getByLabelText("Baseline gap (days)"));
		await user.type(screen.getByLabelText("Baseline gap (days)"), "35");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect(puts()).toHaveLength(1);
		expect(putBody()).toEqual({ ...zeroGap, throttle: { ...throttleSettings, baselineGapDays: 35 } });
	});

	it("shows loaded excluded tags as checked boxes and saves the edited set in enum order", async () => {
		const withFast: SettingsDto = { ...loaded, throttle: { ...throttleSettings, baselineExcludedTags: ["fast"] } };
		vi.mocked(fetch).mockImplementation(async (input, init) => (init?.method === "PUT" ? new Response(init.body as string) : read(input, withFast)));
		const { user } = await open();

		expect(screen.getByRole("checkbox", { name: "Fast" })).toBeChecked();
		expect(screen.queryByRole("region", { name: "Unsaved changes" })).not.toBeInTheDocument();
		await user.click(screen.getByRole("checkbox", { name: "Travel" }));
		await user.click(screen.getByRole("checkbox", { name: "Illness" }));
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
		expect(puts()).toHaveLength(1);
		expect((putBody() as SettingsDto).throttle.baselineExcludedTags).toEqual(["illness", "travel", "fast"]);
	});

	it("puts a 400 on the field it names, stripping the model binder's prefix", async () => {
		vi.mocked(fetch).mockImplementation(async (input, init) =>
			init?.method === "PUT" ? new Response(JSON.stringify({ title: "One or more validation errors occurred.", errors: { "$.throttle.baselineDays": ["Must be 7 to 365."] } }), { status: 400 }) : read(input),
		);
		const { user } = await open();

		await user.clear(screen.getByLabelText("Baseline window (days)"));
		await user.type(screen.getByLabelText("Baseline window (days)"), "500");
		await user.click(screen.getByRole("button", { name: "Save" }));

		const input = await screen.findByLabelText("Baseline window (days)");
		await screen.findByText("Must be 7 to 365.");
		expect(input).toHaveAttribute("aria-invalid", "true");
		expect(input).toHaveAccessibleDescription("Must be 7 to 365.");
		expect(screen.getByLabelText("Minimum baseline days")).toHaveAttribute("aria-invalid", "false");
		expect(screen.queryByRole("alert")).not.toBeInTheDocument();
		expect(screen.queryByRole("status")).not.toBeInTheDocument();
	});

	it("puts the server's baselineGapDays range message on the baseline gap field, not in the alert", async () => {
		vi.mocked(fetch).mockImplementation(async (input, init) =>
			init?.method === "PUT" ? new Response(JSON.stringify({ title: "One or more validation errors occurred.", errors: { "throttle.baselineGapDays": ["Must be between 0 and 365."] } }), { status: 400 }) : read(input),
		);
		const { user } = await open();

		await user.clear(screen.getByLabelText("Baseline gap (days)"));
		await user.type(screen.getByLabelText("Baseline gap (days)"), "400");
		await user.click(screen.getByRole("button", { name: "Save" }));

		const input = await screen.findByLabelText("Baseline gap (days)");
		await screen.findByText("Must be between 0 and 365.");
		expect(input).toHaveAttribute("aria-invalid", "true");
		expect(input).toHaveAccessibleDescription("Recent days the baseline leaves out, so a long dip cannot pull its own baseline down; 0 includes them Must be between 0 and 365.");
		expect(screen.queryByRole("alert")).not.toBeInTheDocument();
		expect((putBody() as SettingsDto).throttle.baselineGapDays).toBe(400);
	});

	it("puts the server's baselineExcludedTags message under the checkboxes", async () => {
		vi.mocked(fetch).mockImplementation(async (input, init) =>
			init?.method === "PUT" ? new Response(JSON.stringify({ title: "One or more validation errors occurred.", errors: { "throttle.baselineExcludedTags": ["Must not list a tag twice."] } }), { status: 400 }) : read(input),
		);
		const { user } = await open();

		await user.click(screen.getByRole("checkbox", { name: "Travel" }));
		await user.click(screen.getByRole("button", { name: "Save" }));

		await screen.findByText("Must not list a tag twice.");
		expect(screen.queryByRole("alert")).not.toBeInTheDocument();
	});

	it("lists errors for unknown keys in an alert", async () => {
		vi.mocked(fetch).mockImplementation(async (input, init) =>
			init?.method === "PUT" ? new Response(JSON.stringify({ title: "Invalid", errors: { "throttle.minimumSignals": ["Too many."], "runClassification.rules[3].name": ["Required."] } }), { status: 400 }) : read(input),
		);
		const { user } = await open();

		await user.type(screen.getByLabelText("Signals needed for a verdict"), "0");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("alert")).toHaveTextContent("Save failed: runClassification.rules[3].name: Required.");
		expect(screen.getByLabelText("Signals needed for a verdict")).toHaveAccessibleDescription("Too many.");
	});

	it("names the title of any other failure", async () => {
		vi.mocked(fetch).mockImplementation(async (input, init) => (init?.method === "PUT" ? new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }) : read(input)));
		const { user } = await open();

		await user.type(screen.getByLabelText("Weight band high (kg)"), "1");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("alert")).toHaveTextContent("Save failed: No database is configured.");
	});

	it("names the HTTP status when the failure has no title", async () => {
		vi.mocked(fetch).mockImplementation(async (input, init) => (init?.method === "PUT" ? new Response("", { status: 502 }) : read(input)));
		const { user } = await open();

		await user.type(screen.getByLabelText("Weight band high (kg)"), "1");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("alert")).toHaveTextContent("Save failed: HTTP 502");
	});

	it("sends nothing for an empty throttle field", async () => {
		const { user } = await open();

		await user.clear(screen.getByLabelText("Baseline window (days)"));
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(screen.getByLabelText("Baseline window (days)")).toHaveAccessibleDescription("Required");
		expect(screen.getByLabelText("Baseline window (days)")).toHaveAttribute("aria-invalid", "true");
		expect(puts()).toHaveLength(0);
	});

	it("sends nothing for a fractional day count", async () => {
		const { user } = await open();

		await user.clear(screen.getByLabelText("HRV average (days)"));
		await user.type(screen.getByLabelText("HRV average (days)"), "3.5");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(screen.getByLabelText("HRV average (days)")).toHaveAccessibleDescription("Enter a whole number");
		expect(puts()).toHaveLength(0);
	});

	it("accepts a fractional multiplier and percentile", async () => {
		const { user } = await open();

		await user.clear(screen.getByLabelText("Sleep floor percentile"));
		await user.type(screen.getByLabelText("Sleep floor percentile"), "12.5");
		await user.click(screen.getByRole("button", { name: "Save" }));

		await screen.findByRole("status");
		expect((putBody() as SettingsDto).throttle.sleepFloorPercentile).toBe(12.5);
	});

	it("saves a set HRV interval floor", async () => {
		const { user } = await open();

		await user.type(screen.getByLabelText("HRV interval floor (ms)"), "54");
		await user.click(screen.getByRole("button", { name: "Save" }));

		await screen.findByRole("status");
		expect((putBody() as SettingsDto).throttle.hrvIntervalsFloorMs).toBe(54);
	});

	it("sends null for an empty HRV interval floor", async () => {
		const { user } = await open();

		// The floor starts empty; a change to another field makes the form saveable while the floor stays null.
		await user.type(screen.getByLabelText("HRV falling window (days)"), "6");
		await user.click(screen.getByRole("button", { name: "Save" }));

		await screen.findByRole("status");
		expect((putBody() as SettingsDto).throttle.hrvIntervalsFloorMs).toBeNull();
	});

	it("sends null for an emptied target", async () => {
		const { user } = await open();

		await user.clear(screen.getByLabelText("Weight band high (kg)"));
		await user.click(screen.getByRole("button", { name: "Save" }));

		await screen.findByRole("status");
		expect((putBody() as SettingsDto).targets).toEqual({
			weightMinKg: 70.5,
			weightMaxKg: null,
			leanMassFloorKg: null,
			plannedQualityRunsPerWeek: 1,
			plannedLongRunsPerWeek: 1,
			plannedStrengthSessionsMin: 2,
			plannedStrengthSessionsPerWeek: 3,
		});
	});

	it("says why the settings cannot be read", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }));

		renderWithProviders(<SettingsPage />, "/settings");

		expect(await screen.findByText("Settings unavailable: No database is configured.")).toBeInTheDocument();
	});

	it("shows the System status card below the settings, and while the settings are loading or failed", async () => {
		await open();
		const card = screen.getByRole("region", { name: "System status" });
		expect(card.compareDocumentPosition(screen.getByRole("region", { name: "Apply to activities" })) & Node.DOCUMENT_POSITION_PRECEDING).toBeTruthy();
	});

	it("shows the System status card when the settings cannot be read", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }));

		renderWithProviders(<SettingsPage />, "/settings");

		expect(await screen.findByText("Settings unavailable: No database is configured.")).toBeInTheDocument();
		expect(screen.getByRole("region", { name: "System status" })).toBeInTheDocument();
	});

	it("shows the System status card while the settings load", () => {
		vi.mocked(fetch).mockImplementation(() => new Promise<Response>(() => undefined));

		renderWithProviders(<SettingsPage />, "/settings");

		expect(screen.getByText("Loading the settings…")).toBeInTheDocument();
		expect(screen.getByRole("region", { name: "System status" })).toBeInTheDocument();
	});

	it("lists the zone profile history on the page", async () => {
		await open();

		const row = (await screen.findAllByRole("row"))[1];
		expect(within(row).getByText("2026-01-01")).toBeInTheDocument();
		expect(within(row).getByText("Percent of max HR")).toBeInTheDocument();
	});

	it("appends a percentMax profile with null floors, then refreshes and resets the form", async () => {
		const { user } = await open();
		await screen.findByRole("table");

		await user.type(screen.getByLabelText("Valid from"), "2026-12-01");
		await user.type(screen.getByLabelText("Max HR (bpm)"), "190");
		await user.type(screen.getByLabelText("Resting HR (bpm)"), "50");
		await user.click(screen.getByRole("button", { name: "Add profile" }));

		expect(await screen.findByText("Profile saved; activities reprocessed")).toBeInTheDocument();
		expect(JSON.parse(posts("/settings/hr-zones")[0].body as string)).toEqual({
			validFrom: "2026-12-01",
			method: "percentMax",
			maxHrBpm: 190,
			restingHrBpm: 50,
			z1Floor: null,
			z2Floor: null,
			z3Floor: null,
			z4Floor: null,
			z5Floor: null,
			note: null,
		});
		await waitFor(() => expect(vi.mocked(fetch).mock.calls.filter((call) => String(call[0]).endsWith("/settings/hr-zones") && call[1]?.method === undefined)).toHaveLength(2));
		expect(screen.getByLabelText("Max HR (bpm)")).toHaveValue(null);
		expect(puts()).toHaveLength(0);
	});

	it("appends a garmin profile with its five floors and a note", async () => {
		const { user } = await open();
		await screen.findByRole("table");

		await user.type(screen.getByLabelText("Valid from"), "2026-12-01");
		await user.selectOptions(screen.getByLabelText("Method"), "garmin");
		await user.type(screen.getByLabelText("Max HR (bpm)"), "190");
		await user.type(screen.getByLabelText("Resting HR (bpm)"), "50");
		for (const [zone, floor] of [100, 120, 140, 160, 180].entries()) {
			await user.type(screen.getByLabelText(`Z${zone + 1} floor (bpm)`), String(floor));
		}

		await user.type(screen.getByLabelText("Note"), "Lab test");
		await user.click(screen.getByRole("button", { name: "Add profile" }));

		await screen.findByText("Profile saved; activities reprocessed");
		expect(JSON.parse(posts("/settings/hr-zones")[0].body as string)).toMatchObject({ method: "garmin", z1Floor: 100, z2Floor: 120, z3Floor: 140, z4Floor: 160, z5Floor: 180, note: "Lab test" });
	});

	it("shows the 409 title on the valid-from field", async () => {
		const conflict = new Response(JSON.stringify({ title: "A profile with that validFrom exists; replace it with PUT /api/settings/hr-zones/{validFrom}." }), { status: 409 });
		vi.mocked(fetch).mockImplementation(async (input, init) => (init?.method === "POST" ? conflict : new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [profile] : loaded))));
		const { user } = await open();
		await screen.findByRole("table");

		await user.type(screen.getByLabelText("Valid from"), "2026-01-01");
		await user.type(screen.getByLabelText("Max HR (bpm)"), "190");
		await user.type(screen.getByLabelText("Resting HR (bpm)"), "50");
		await user.click(screen.getByRole("button", { name: "Add profile" }));

		expect(await screen.findByRole("alert")).toHaveTextContent("A profile with that validFrom exists; replace it with PUT /api/settings/hr-zones/{validFrom}.");
		expect(screen.getByLabelText("Valid from")).toHaveAccessibleDescription("A profile with that validFrom exists; replace it with PUT /api/settings/hr-zones/{validFrom}.");
		expect(screen.getByLabelText("Valid from")).toHaveAttribute("aria-invalid", "true");
		expect(reprocessBodies()).toEqual([]);
	});

	describe("zone profile edit and reprocess", () => {
		const newest: HrZoneProfileDto = { ...profile, id: 2, validFrom: "2026-06-01" };

		function serve(extra?: (input: RequestInfo | URL, init?: RequestInit) => Response | undefined) {
			vi.mocked(fetch).mockImplementation(async (input, init) => {
				const custom = extra?.(input, init);
				if (custom !== undefined) {
					return custom;
				}

				if (init?.method === "PUT" && String(input).includes("/hr-zones/")) {
					return new Response(JSON.stringify({ ...JSON.parse(init.body as string), id: 1 }));
				}

				if (init?.method === "POST") {
					return new Response(init.body as string, { status: 201 });
				}

				return new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [newest, profile] : loaded));
			});
		}

		it("edits a profile: PUT by date, says it was saved and reprocessed, and refreshes the activity queries", async () => {
			serve();
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			expect(screen.getByRole("heading", { name: "Edit the profile valid from 2026-01-01" })).toBeInTheDocument();
			expect(screen.getByLabelText("Valid from")).toHaveValue("2026-01-01");
			await user.clear(screen.getByLabelText("Max HR (bpm)"));
			await user.type(screen.getByLabelText("Max HR (bpm)"), "195");
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			expect(await screen.findByText("Profile saved; activities reprocessed")).toBeInTheDocument();
			const [[url, init]] = hrZonePuts();
			expect(url).toBe("/autonomics/api/settings/hr-zones/2026-01-01");
			expect(JSON.parse(init.body as string)).toMatchObject({ validFrom: "2026-01-01", maxHrBpm: 195, z1Floor: 95, note: null });
			expect(reprocessBodies()).toEqual([]);
			expect(screen.getByRole("heading", { name: "Add a profile" })).toBeInTheDocument();
			expect(screen.getByLabelText("Valid from")).toHaveValue("");
			expect(posts("/settings/hr-zones")).toHaveLength(0);
		});

		it("refreshes what reads activities after a profile save", async () => {
			serve();
			const { client, user } = await open();
			for (const key of ["summary", "weekly", "runs", "strength"]) {
				client.setQueryData([key, "a", "b"], {});
			}

			await screen.findByRole("table");
			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			await screen.findByText("Profile saved; activities reprocessed");
			expect(reprocessBodies()).toEqual([]);
			for (const key of ["summary", "weekly", "runs", "strength"]) {
				expect(client.getQueryState([key, "a", "b"])?.isInvalidated).toBe(true);
			}
		});

		it("cancels an edit back to the empty Add form", async () => {
			serve();
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-06-01" }));
			await user.click(screen.getByRole("button", { name: "Cancel" }));

			expect(screen.getByRole("heading", { name: "Add a profile" })).toBeInTheDocument();
			expect(screen.getByLabelText("Valid from")).toHaveValue("");
			expect(screen.getByLabelText("Max HR (bpm)")).toHaveValue(null);
		});

		it("adds before the oldest without a client reprocess", async () => {
			serve();
			const { user } = await open();
			await screen.findByRole("table");

			await user.type(screen.getByLabelText("Valid from"), "2025-03-10");
			await user.type(screen.getByLabelText("Max HR (bpm)"), "190");
			await user.type(screen.getByLabelText("Resting HR (bpm)"), "50");
			await user.click(screen.getByRole("button", { name: "Add profile" }));

			expect(await screen.findByText("Profile saved; activities reprocessed")).toBeInTheDocument();
			expect(reprocessBodies()).toEqual([]);
		});

		it("keeps the saved profile and names the failed reprocess when the save answers 500", async () => {
			serve((input, init) =>
				init?.method === "PUT" && String(input).includes("/hr-zones/")
					? new Response(JSON.stringify({ type: "urn:autonomics:problem:reprocess-integrity", title: "Profile saved; the reprocess failed.", detail: "Activity 90000000010 cannot be used." }), { status: 500 })
					: undefined,
			);
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			expect(await screen.findByRole("alert")).toHaveTextContent("Saved. Reprocessing failed: Profile saved; the reprocess failed. Use Apply to activities below to retry.");
			expect(screen.queryByRole("button", { name: "Retry" })).not.toBeInTheDocument();
			expect(screen.getAllByRole("row")).toHaveLength(3);
			expect(hrZonePuts()).toHaveLength(1);
		});

		it("refreshes the stored state, resets the draft and points to Apply after a stored-write 500", async () => {
			serve((input, init) =>
				init?.method === "PUT" && String(input).includes("/hr-zones/")
					? new Response(JSON.stringify({ type: "urn:autonomics:problem:reprocess-integrity", title: "Profile saved; the reprocess failed.", detail: "Activity 90000000010 cannot be used." }), { status: 500 })
					: undefined,
			);
			const { client, user } = await open();
			client.setQueryData(["body", "goal", "2026-11-12"], bodyGoal);
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			expect(await screen.findByRole("alert")).toHaveTextContent("Saved. Reprocessing failed: Profile saved; the reprocess failed. Use Apply to activities below to retry.");
			await waitFor(() => expect(settingsGets()).toBeGreaterThanOrEqual(2));
			await waitFor(() => expect(hrZoneGets()).toBeGreaterThanOrEqual(2));
			expect(client.getQueryState(queryKeys.throttle())?.isInvalidated).toBe(true);
			expect(client.getQueryState(["body", "goal", "2026-11-12"])?.isInvalidated).toBe(true);
			expect(screen.getByRole("button", { name: "Add profile" })).toBeInTheDocument();
			expect(screen.queryByRole("button", { name: "Save changes" })).not.toBeInTheDocument();
			expect(screen.queryByRole("heading", { name: "Edit the profile valid from 2026-01-01" })).not.toBeInTheDocument();
		});

		it("reads the reprocess-integrity message as one sentence", async () => {
			serve((input, init) =>
				init?.method === "PUT" && String(input).includes("/hr-zones/")
					? new Response(JSON.stringify({ type: "urn:autonomics:problem:reprocess-integrity", title: "Profile saved; the reprocess failed.", detail: "Activity 90000000010 cannot be used." }), { status: 500 })
					: undefined,
			);
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			const alert = await screen.findByRole("alert");
			expect(alert.textContent).toBe("Saved. Reprocessing failed: Profile saved; the reprocess failed. Use Apply to activities below to retry.");
		});

		it("shows a 404 on replace as a form alert", async () => {
			serve((input, init) => (init?.method === "PUT" && String(input).includes("/hr-zones/") ? new Response(JSON.stringify({ title: "No profile is valid from 2026-01-01." }), { status: 404 }) : undefined));
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			expect(await screen.findByText("Save failed: No profile is valid from 2026-01-01.")).toBeInTheDocument();
			expect(reprocessBodies()).toEqual([]);
			expect(screen.getByRole("heading", { name: "Edit the profile valid from 2026-01-01" })).toBeInTheDocument();
		});

		function serveMutableList(initial: HrZoneProfileDto[], deleteAnswer?: (date: string, remove: () => void) => Response) {
			const list = [...initial];
			serve((input, init) => {
				const marker = "/settings/hr-zones/";
				if (init?.method === "DELETE" && String(input).includes(marker)) {
					const date = decodeURIComponent(String(input).split(marker)[1]);
					const remove = () => {
						const at = list.findIndex((entry) => entry.validFrom === date);
						if (at >= 0) {
							list.splice(at, 1);
						}
					};
					if (deleteAnswer !== undefined) {
						return deleteAnswer(date, remove);
					}

					remove();
					return new Response(null, { status: 204 });
				}

				if (!init?.method && String(input).endsWith("/hr-zones")) {
					return new Response(JSON.stringify(list));
				}

				return undefined;
			});
		}

		it("deletes after a confirm: DELETE by date, no client reprocess, refreshes the list and the activity queries, focuses the outcome", async () => {
			serveMutableList([newest, profile]);
			const { client, user } = await open();
			for (const resource of activityResources) {
				client.setQueryData([resource, "a", "b"], {});
			}

			await screen.findByRole("table");
			await user.click(screen.getByRole("button", { name: "Delete 2026-06-01" }));
			expect(hrZoneDeletes()).toEqual([]);
			expect(screen.getByRole("button", { name: "Cancel deleting 2026-06-01" })).toHaveFocus();
			await user.click(screen.getByRole("button", { name: "Confirm delete 2026-06-01" }));

			const status = await screen.findByRole("status");
			expect(status).toHaveTextContent("Profile 2026-06-01 deleted; activities reprocessed");
			expect(status).toHaveFocus();
			expect(hrZoneDeletes()).toEqual(["/autonomics/api/settings/hr-zones/2026-06-01"]);
			expect(reprocessBodies()).toEqual([]);
			await waitFor(() => expect(screen.getAllByRole("row")).toHaveLength(2));
			for (const resource of activityResources) {
				expect(client.getQueryState([resource, "a", "b"])?.isInvalidated).toBe(true);
			}
		});

		it("cancels a delete without a request", async () => {
			serveMutableList([newest, profile]);
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Delete 2026-06-01" }));
			await user.click(screen.getByRole("button", { name: "Cancel deleting 2026-06-01" }));

			expect(screen.getByRole("button", { name: "Delete 2026-06-01" })).toHaveFocus();
			expect(hrZoneDeletes()).toEqual([]);
			expect(screen.getAllByRole("row")).toHaveLength(3);
		});

		it("deletes the last profile and shows the empty history", async () => {
			serveMutableList([profile]);
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Delete 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Confirm delete 2026-01-01" }));

			expect(await screen.findByRole("status")).toHaveTextContent("Profile 2026-01-01 deleted; activities reprocessed");
			await waitFor(() => expect(screen.queryByRole("table")).not.toBeInTheDocument());
			expect(screen.getByText(/activities have no HR zones until a profile is added and activities are reprocessed/)).toBeInTheDocument();
		});

		it("names a concurrent delete's 404 and drops the row", async () => {
			serveMutableList([newest, profile], (_date, remove) => {
				remove();
				return new Response(JSON.stringify({ title: "No profile has validFrom 2026-06-01." }), { status: 404, headers: { "Content-Type": "application/problem+json" } });
			});
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Delete 2026-06-01" }));
			await user.click(screen.getByRole("button", { name: "Confirm delete 2026-06-01" }));

			expect(await screen.findByRole("alert")).toHaveTextContent("Delete failed: No profile has validFrom 2026-06-01.");
			await waitFor(() => expect(screen.getAllByRole("row")).toHaveLength(2));
		});

		it("keeps the delete and names the failed reprocess on a 500", async () => {
			serveMutableList([newest, profile], (_date, remove) => {
				remove();
				return new Response(JSON.stringify({ type: "urn:autonomics:problem:reprocess-integrity", title: "Profile deleted; the reprocess failed.", detail: "Activity 90000000010 cannot be used." }), {
					status: 500,
					headers: { "Content-Type": "application/problem+json" },
				});
			});
			const { client, user } = await open();
			client.setQueryData(["summary", "a", "b"], {});
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Delete 2026-06-01" }));
			await user.click(screen.getByRole("button", { name: "Confirm delete 2026-06-01" }));

			expect(await screen.findByRole("alert")).toHaveTextContent("Profile deleted; the reprocess failed: Activity 90000000010 cannot be used.");
			await waitFor(() => expect(screen.getAllByRole("row")).toHaveLength(2));
			expect(client.getQueryState(["summary", "a", "b"])?.isInvalidated).toBe(true);
		});

		it("keeps the row on a 503", async () => {
			serveMutableList([newest, profile], () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503, headers: { "Content-Type": "application/problem+json" } }));
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Delete 2026-06-01" }));
			await user.click(screen.getByRole("button", { name: "Confirm delete 2026-06-01" }));

			expect(await screen.findByRole("alert")).toHaveTextContent("Delete failed: No database is configured.");
			expect(screen.getAllByRole("row")).toHaveLength(3);
			expect(screen.getByRole("button", { name: "Delete 2026-06-01" })).toBeEnabled();
		});

		it("a save closes an open delete confirm", async () => {
			serveMutableList([newest, profile]);
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Delete 2026-06-01" }));
			await user.click(screen.getByRole("button", { name: "Add profile" }));

			expect(screen.queryByRole("button", { name: "Confirm delete 2026-06-01" })).not.toBeInTheDocument();
			expect(screen.getByRole("button", { name: "Delete 2026-06-01" })).toBeInTheDocument();
		});
	});

	it("binds 400 errors to the restingHrBpm and z1Floor inputs", async () => {
		const bad = new Response(JSON.stringify({ title: "Invalid", errors: { "$.restingHrBpm": ["Must be below max."], z1Floor: ["Give all five floors or none."] } }), { status: 400 });
		vi.mocked(fetch).mockImplementation(async (input, init) => (init?.method === "POST" ? bad : new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [profile] : loaded))));
		const { user } = await open();
		await screen.findByRole("table");

		await user.type(screen.getByLabelText("Valid from"), "2026-12-01");
		await user.type(screen.getByLabelText("Max HR (bpm)"), "190");
		await user.type(screen.getByLabelText("Resting HR (bpm)"), "250");
		await user.type(screen.getByLabelText("Z1 floor (bpm)"), "100");
		await user.click(screen.getByRole("button", { name: "Add profile" }));

		await screen.findByText("Must be below max.");
		expect(screen.getByLabelText("Resting HR (bpm)")).toHaveAccessibleDescription("Must be below max.");
		expect(screen.getByLabelText("Z1 floor (bpm)")).toHaveAccessibleDescription("Give all five floors or none.");
	});

	it("shows the empty history", async () => {
		vi.mocked(fetch).mockImplementation(async (input) => new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [] : loaded)));
		await open();

		expect(await screen.findByText(/activities have no HR zones until a profile is added/)).toBeInTheDocument();
	});

	it("reprocesses the activities, says how many rows, and refreshes what reads them", async () => {
		const { client, user } = await open();
		client.setQueryData(["summary", "a", "b"], {});
		client.setQueryData(["runs", "comparisons", "a", "b"], {});
		client.setQueryData(["weekly", "a", "b"], {});
		client.setQueryData(["strength", "a", "b"], {});

		await user.click(screen.getByRole("button", { name: "Reprocess activities" }));

		expect(await screen.findByText("Reprocessed 42 activities")).toBeInTheDocument();
		const call = vi.mocked(fetch).mock.calls.find((c) => String(c[0]).endsWith("/reprocess"));
		expect(call?.[0]).toBe("/autonomics/api/reprocess");
		expect(call?.[1]?.body).toBe('{"from":null,"to":null,"scope":"activities"}');
		expect(client.getQueryState(["summary", "a", "b"])?.isInvalidated).toBe(true);
		expect(client.getQueryState(["runs", "comparisons", "a", "b"])?.isInvalidated).toBe(true);
		expect(client.getQueryState(["weekly", "a", "b"])?.isInvalidated).toBe(true);
		expect(client.getQueryState(["strength", "a", "b"])?.isInvalidated).toBe(true);
	});

	it("says why a reprocess failed and disables the button while it runs", async () => {
		let release: (response: Response) => void = () => undefined;
		vi.mocked(fetch).mockImplementation(async (input) => {
			if (String(input).endsWith("/reprocess")) {
				return new Promise<Response>((resolve) => (release = resolve));
			}

			return read(input);
		});
		const { user } = await open();

		await user.click(screen.getByRole("button", { name: "Reprocess activities" }));
		expect(screen.getByRole("button", { name: "Reprocessing…" })).toBeDisabled();
		release(new Response(JSON.stringify({ title: "No database is configured.", detail: "Nothing to rebuild." }), { status: 503 }));

		expect(await screen.findByText("Reprocess failed: Nothing to rebuild.")).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Reprocess activities" })).toBeEnabled();
	});

	describe("run rules", () => {
		beforeEach(() => {
			vi.mocked(fetch).mockImplementation(async (input, init) => {
				if (init?.method === "PUT") {
					return new Response(init.body as string);
				}

				if (init?.method === "POST") {
					return new Response(JSON.stringify({ from: null, to: null, dailyWellnessRows: 0, bodyMeasurementRows: 0, activityRows: 42 }));
				}

				return new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [] : twoRules));
			});
		});

		it("makes the page dirty on a rules-only edit and keeps throttle and targets deep-equal in the PUT", async () => {
			const { user } = await open();
			expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();

			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			expect(screen.getByRole("button", { name: "Save" })).toBeEnabled();
			await user.click(screen.getByRole("button", { name: "Save" }));

			await screen.findByText("Settings saved");
			const body = putBody() as SettingsDto;
			expect(body.runClassification.rules.map((r) => r.name)).toEqual(["Hill run", "Easy run"]);
			expect(body.throttle).toEqual(twoRules.throttle);
			expect(body.targets).toEqual(twoRules.targets);
		});

		it("says the activities were reprocessed and refreshes what reads activities after a rules save", async () => {
			const { client, user } = await open();
			for (const resource of activityResources) {
				client.setQueryData([resource, "a", "b"], {});
			}

			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByText("Activities reprocessed with the new rules")).toBeInTheDocument();
			expect(reprocessBodies()).toEqual([]);
			for (const resource of activityResources) {
				expect(client.getQueryState([resource, "a", "b"])?.isInvalidated).toBe(true);
			}
		});

		it("names the failed reprocess when the rules save answers 500", async () => {
			vi.mocked(fetch).mockImplementation(async (input, init) =>
				init?.method === "PUT"
					? new Response(JSON.stringify({ type: "urn:autonomics:problem:reprocess-integrity", title: "Settings saved; the reprocess failed.", detail: "Activity 90000000010 cannot be used." }), { status: 500 })
					: new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [] : twoRules)),
			);
			const { user } = await open();

			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByRole("alert")).toHaveTextContent("Saved. Reprocessing failed: Settings saved; the reprocess failed. Use Apply to activities below to retry.");
		});

		it("refreshes the stored state, resets the draft and points to Apply after a stored rules-save 500", async () => {
			vi.mocked(fetch).mockImplementation(async (input, init) =>
				init?.method === "PUT"
					? new Response(JSON.stringify({ type: "urn:autonomics:problem:reprocess-integrity", title: "Settings saved; the reprocess failed.", detail: "Activity 90000000010 cannot be used." }), { status: 500 })
					: new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [] : twoRules)),
			);
			const { client, user } = await open();
			client.setQueryData(["body", "goal", "2026-11-12"], bodyGoal);

			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByRole("alert")).toHaveTextContent("Saved. Reprocessing failed: Settings saved; the reprocess failed. Use Apply to activities below to retry.");
			await waitFor(() => expect(settingsGets()).toBeGreaterThanOrEqual(2));
			await waitFor(() => expect(hrZoneGets()).toBeGreaterThanOrEqual(2));
			expect(client.getQueryState(queryKeys.throttle())?.isInvalidated).toBe(true);
			expect(client.getQueryState(["body", "goal", "2026-11-12"])?.isInvalidated).toBe(true);
			expect(screen.queryByRole("region", { name: "Unsaved changes" })).not.toBeInTheDocument();
			expect(screen.getByRole("heading", { level: 3, name: "Rule 1 · Easy run · baseRecovery" })).toBeInTheDocument();
		});

		it("Discard restores the rules and clears the field errors and the form error", async () => {
			vi.mocked(fetch).mockImplementation(async (input, init) =>
				init?.method === "PUT"
					? new Response(JSON.stringify({ title: "Invalid", errors: { "$.runClassification.rules[0].namePattern": ["Not a valid regex."], "bogus.key": ["Nope."] } }), { status: 400 })
					: new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [] : twoRules)),
			);
			const { user } = await open();
			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			await user.click(screen.getByRole("button", { name: "Save" }));
			expect(await screen.findByRole("alert")).toHaveTextContent("Save failed: bogus.key: Nope.");
			expect(screen.getByLabelText("Name regex (rule 1)")).toHaveAccessibleDescription("Not a valid regex.");

			await user.click(screen.getByRole("button", { name: "Discard" }));

			expect(screen.queryByRole("region", { name: "Unsaved changes" })).not.toBeInTheDocument();
			expect(screen.getByRole("heading", { level: 3, name: "Rule 1 · Easy run · baseRecovery" })).toBeInTheDocument();
			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			expect(screen.queryByRole("alert")).not.toBeInTheDocument();
			expect(screen.queryByText("Not a valid regex.")).not.toBeInTheDocument();
		});

		it("says why the reprocess failed", async () => {
			const { user } = await open();
			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			await user.click(screen.getByRole("button", { name: "Save" }));
			await screen.findByText("Activities reprocessed with the new rules");
			vi.mocked(fetch).mockImplementation(async (input, init) => (init?.method === "POST" ? new Response(JSON.stringify({ title: "Garmin is busy." }), { status: 503 }) : read(input, twoRules)));

			await user.click(screen.getByRole("button", { name: "Reprocess activities" }));

			expect(await screen.findByText("Reprocess failed: Garmin is busy.")).toBeInTheDocument();
		});

		it("adds a rule, removes one, and parses comma-separated type keys", async () => {
			const { user } = await open();

			await user.click(screen.getByRole("button", { name: "Remove rule 1" }));
			await user.click(screen.getByRole("button", { name: "Add rule" }));
			await user.type(screen.getByLabelText("Name (rule 2)"), "Track");
			await user.type(screen.getByLabelText("Type keys (rule 2)"), "running, track_running ,");
			await user.selectOptions(screen.getByLabelText("Workout type (rule 2)"), "intervals");
			await user.click(screen.getByRole("button", { name: "Save" }));

			await screen.findByText("Settings saved");
			expect((putBody() as SettingsDto).runClassification.rules).toEqual([
				second,
				expect.objectContaining({ name: "Track", workoutType: "intervals", typeKeys: ["running", "track_running"], zone: null, structuredWorkout: null, namePattern: null }),
			]);
		});

		it("binds a 400 on rules[1].namePattern to rule 2's regex input", async () => {
			vi.mocked(fetch).mockImplementation(async (input, init) =>
				init?.method === "PUT"
					? new Response(JSON.stringify({ title: "Invalid", errors: { "$.runClassification.rules[1].namePattern": ["Not a valid regex."] } }), { status: 400 })
					: new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [] : twoRules)),
			);
			const { user } = await open();

			await user.click(screen.getByRole("button", { name: "Edit rule 2" }));
			await user.type(screen.getByLabelText("Name regex (rule 2)"), "(");
			await user.click(screen.getByRole("button", { name: "Save" }));

			await screen.findByText("Not a valid regex.");
			expect(screen.getByLabelText("Name regex (rule 2)")).toHaveAccessibleDescription("Not a valid regex.");
			expect(screen.queryByLabelText("Name regex (rule 1)")).not.toBeInTheDocument();
			expect(screen.queryByRole("alert")).not.toBeInTheDocument();
		});

		it("opens a collapsed rule when the server rejects it", async () => {
			vi.mocked(fetch).mockImplementation(async (input, init) =>
				init?.method === "PUT"
					? new Response(JSON.stringify({ title: "Invalid", errors: { "$.runClassification.rules[1].namePattern": ["Not a valid regex."] } }), { status: 400 })
					: new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [] : twoRules)),
			);
			const { user } = await open();
			await user.click(screen.getByRole("button", { name: "Edit rule 2" }));
			await user.type(screen.getByLabelText("Name regex (rule 2)"), "(");
			await user.click(screen.getByRole("button", { name: "Edit rule 2" }));
			expect(screen.queryByLabelText("Name regex (rule 2)")).not.toBeInTheDocument();

			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByLabelText("Name regex (rule 2)")).toHaveAccessibleDescription("Not a valid regex.");
		});

		it("opens a collapsed rule when its number does not parse", async () => {
			const { user } = await open();
			await user.click(screen.getByRole("button", { name: "Edit rule 1" }));
			await user.type(screen.getByLabelText("HR zone (1-5) (rule 1)"), "2.5");
			await user.click(screen.getByRole("button", { name: "Edit rule 1" }));

			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(screen.getByLabelText("HR zone (1-5) (rule 1)")).toHaveAttribute("aria-invalid", "true");
		});

		it("sends nothing for a fractional rule zone and says why", async () => {
			const { user } = await open();

			await user.click(screen.getByRole("button", { name: "Edit rule 1" }));
			await user.type(screen.getByLabelText("HR zone (1-5) (rule 1)"), "2.5");
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(screen.getByLabelText("HR zone (1-5) (rule 1)")).toHaveAccessibleDescription("Enter a whole number");
			expect(puts()).toHaveLength(0);
		});

		it("moves a rule down in the PUT", async () => {
			const { user } = await open();

			await user.click(screen.getByRole("button", { name: "Move rule 1 down" }));
			await user.click(screen.getByRole("button", { name: "Save" }));

			await screen.findByText("Settings saved");
			expect((putBody() as SettingsDto).runClassification.rules.map((r) => r.name)).toEqual(["Hill run", "Easy run"]);
		});
	});

	describe("strength progression", () => {
		it("saves the edited rep ranges with the rest of the settings and invalidates the strength queries", async () => {
			const { client, user } = await open();
			client.setQueryData(["strength", "2026-11-10", "2026-12-09"], {});
			client.setQueryData(queryKeys.settings(), withStrength);
			expect(await screen.findByLabelText("Exercise (1)")).toHaveValue("Leg Press");
			expect(screen.getByLabelText("Max reps (1)")).toHaveAttribute("step", "1");
			expect(screen.getByLabelText("Increment kg (1)")).toHaveAttribute("step", "any");
			expect(screen.getByLabelText("Max reps (1)")).toHaveClass("tabular-nums");
			expect(screen.queryByText(/No exercise has a rep range yet/)).not.toBeInTheDocument();
			await user.clear(screen.getByLabelText("Max reps (1)"));
			await user.type(screen.getByLabelText("Max reps (1)"), "15");
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
			expect((putBody() as SettingsDto).strength).toEqual({ exercises: [{ exercise: "Leg Press", minReps: 8, maxReps: 15, incrementKg: 2.5 }] });
			expect(client.getQueryState(["strength", "2026-11-10", "2026-12-09"])?.isInvalidated).toBe(true);
		});

		it("keeps the stored rep ranges when a save does not touch them", async () => {
			const { client, user } = await open();
			client.setQueryData(queryKeys.settings(), withStrength);
			await screen.findByLabelText("Exercise (1)");
			await user.clear(screen.getByLabelText("Baseline window (days)"));
			await user.type(screen.getByLabelText("Baseline window (days)"), "90");
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
			expect((putBody() as SettingsDto).strength).toEqual({ exercises: [{ exercise: "Leg Press", minReps: 8, maxReps: 12, incrementKg: 2.5 }] });
		});

		it("shows a strength 400 on the exercise input it names", async () => {
			const { client, user } = await open();
			client.setQueryData(queryKeys.settings(), withStrength);
			await screen.findByLabelText("Exercise (1)");
			vi.mocked(fetch).mockImplementation(async (input, init) =>
				init?.method === "PUT" ? new Response(JSON.stringify({ title: "Invalid", errors: { "strength.exercises[0].maxReps": ["Must be between 1 and 100."] } }), { status: 400 }) : read(input),
			);
			await user.clear(screen.getByLabelText("Max reps (1)"));
			await user.type(screen.getByLabelText("Max reps (1)"), "101");
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(screen.getByLabelText("Max reps (1)")).toHaveAccessibleDescription(/Must be between 1 and 100\./);
			expect(screen.getByLabelText("Max reps (1)")).toHaveClass("border-bad");
		});

		it("refuses a blank exercise row with a client-side Required error and no PUT", async () => {
			const { client, user } = await open();
			client.setQueryData(queryKeys.settings(), withStrength);
			await screen.findByLabelText("Exercise (1)");
			await user.click(screen.getByRole("button", { name: "Add exercise" }));
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(screen.getByLabelText("Exercise (2)")).toHaveAccessibleDescription(/Required/);
			expect(screen.getByLabelText("Min reps (2)")).toHaveAccessibleDescription(/Required/);
			expect(vi.mocked(fetch).mock.calls.some((call) => call[1]?.method === "PUT")).toBe(false);
		});
	});

	describe("training calendar", () => {
		it("saves the edited blocks and invalidates the summary and the throttle", async () => {
			const { client, user } = await open();
			client.setQueryData(queryKeys.settings(), withBlock);
			client.setQueryData(queryKeys.summary("2026-11-10", "2026-12-09"), null);
			await screen.findByLabelText("Name (1)");
			fireEvent.change(screen.getByLabelText("Name (1)"), { target: { value: "Summer base" } });
			fireEvent.change(screen.getByLabelText("End (1)"), { target: { value: "2026-05-24" } });
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
			expect((putBody() as SettingsDto).trainingCalendar).toEqual({ blocks: [{ ...springBlock, name: "Summer base", endDate: "2026-05-24" }] });
			expect(client.getQueryState(queryKeys.summary("2026-11-10", "2026-12-09"))?.isInvalidated).toBe(true);
			expect(client.getQueryState(["throttle"])?.isInvalidated).toBe(true);
		});

		it("keeps the stored blocks when a save does not touch them", async () => {
			const { client, user } = await open();
			client.setQueryData(queryKeys.settings(), withBlock);
			await screen.findByLabelText("Name (1)");
			await user.clear(screen.getByLabelText("Baseline window (days)"));
			await user.type(screen.getByLabelText("Baseline window (days)"), "90");
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByRole("status")).toHaveTextContent("Settings saved");
			expect((putBody() as SettingsDto).trainingCalendar).toEqual({ blocks: [springBlock] });
		});

		it("shows a calendar 400 on the block input it names", async () => {
			const { client, user } = await open();
			client.setQueryData(queryKeys.settings(), withBlock);
			await screen.findByLabelText("Name (1)");
			vi.mocked(fetch).mockImplementation(async (input, init) =>
				init?.method === "PUT" ? new Response(JSON.stringify({ title: "Invalid", errors: { "trainingCalendar.blocks[0].startDate": ["Must not overlap an earlier block."] } }), { status: 400 }) : read(input),
			);
			await user.type(screen.getByLabelText("Name (1)"), "!");
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(screen.getByLabelText("Start (1)")).toHaveAccessibleDescription(/Must not overlap an earlier block\./);
			expect(screen.getByLabelText("Start (1)")).toHaveClass("border-bad");
		});

		it("refuses a blank block row with a client-side Required error and no PUT", async () => {
			const { user } = await open();
			await screen.findByRole("button", { name: "Add block" });
			await user.click(screen.getByRole("button", { name: "Add block" }));
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(screen.getByLabelText("Name (1)")).toHaveAccessibleDescription(/Required/);
			expect(screen.getByLabelText("Start (1)")).toHaveAccessibleDescription(/Required/);
			expect(vi.mocked(fetch).mock.calls.some((call) => call[1]?.method === "PUT")).toBe(false);
		});

		it("refuses an unknown wave token with a client-side error and no PUT", async () => {
			const { client, user } = await open();
			client.setQueryData(queryKeys.settings(), withBlock);
			await screen.findByLabelText("Name (1)");
			await user.type(screen.getByLabelText("Wave weeks (1)"), "fly");
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(screen.getByLabelText("Wave weeks (1)")).toHaveAccessibleDescription(/Enter build, deload, push or test/);
			expect(vi.mocked(fetch).mock.calls.some((call) => call[1]?.method === "PUT")).toBe(false);
		});
	});
});
