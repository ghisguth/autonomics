import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import type { HrZoneProfileDto, RunClassificationRule, SettingsDto } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { greenDay, throttleSettings } from "../throttle/testFixtures";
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
	runClassification: { rules: [rule] },
	targets: { weightMinKg: 70.5, weightMaxKg: 78, leanMassFloorKg: null },
	updatedAt: "2026-12-01T10:00:00Z",
};

const profile: HrZoneProfileDto = { id: 1, validFrom: "2026-01-01", method: "percentMax", maxHrBpm: 190, restingHrBpm: 50, z1Floor: 95, z2Floor: 114, z3Floor: 133, z4Floor: 152, z5Floor: 171, note: null };

const second: RunClassificationRule = { ...rule, name: "Hill run", workoutType: "trail", typeKeys: [] };
const twoRules: SettingsDto = { ...loaded, runClassification: { rules: [rule, second] } };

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

function reprocessBodies(): unknown[] {
	return vi
		.mocked(fetch)
		.mock.calls.filter((call) => call[1]?.method === "POST" && String(call[0]).endsWith("/reprocess"))
		.map((call) => JSON.parse(call[1]?.body as string));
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
		expect(screen.getByLabelText("Weight band low (kg)")).toHaveValue(70.5);
		expect(screen.getByLabelText("Lean mass floor (kg)")).toHaveValue(null);
		expect(within(screen.getByRole("group", { name: "Readiness Throttle" })).getAllByRole("spinbutton")).toHaveLength(13);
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
			targets: { weightMinKg: null, weightMaxKg: 78, leanMassFloorKg: 55.5 },
		});
		expect((putBody() as SettingsDto).runClassification).toEqual({ rules: [rule] });
		expect(client.getQueryState(["throttle"])?.isInvalidated).toBe(true);
		expect(client.getQueryState(["throttle", "history", "2026-11-10", "2026-12-09"])?.isInvalidated).toBe(true);
		expect(client.getQueryData<SettingsDto>(["settings"])?.throttle.baselineDays).toBe(90);
		expect(screen.queryByRole("region", { name: "Unsaved changes" })).not.toBeInTheDocument();
		expect(screen.queryByText("Run rules apply after a reprocess")).not.toBeInTheDocument();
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

	it("sends null for an emptied target", async () => {
		const { user } = await open();

		await user.clear(screen.getByLabelText("Weight band high (kg)"));
		await user.click(screen.getByRole("button", { name: "Save" }));

		await screen.findByRole("status");
		expect((putBody() as SettingsDto).targets).toEqual({ weightMinKg: 70.5, weightMaxKg: null, leanMassFloorKg: null });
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

		expect(await screen.findByText(/Profile saved; reprocessed 42 activities from 2026-12-01 onward/)).toBeInTheDocument();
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

		await screen.findByText(/Profile saved; reprocessed 42 activities/);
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
					return String(input).endsWith("/reprocess") ? new Response(JSON.stringify({ from: null, to: null, dailyWellnessRows: 0, bodyMeasurementRows: 0, activityRows: 7 })) : new Response(init.body as string, { status: 201 });
				}

				return new Response(JSON.stringify(String(input).endsWith("/hr-zones") ? [newest, profile] : loaded));
			});
		}

		it("edits a profile: PUT by date, then a reprocess up to the day before the next profile", async () => {
			serve();
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			expect(screen.getByRole("heading", { name: "Edit the profile valid from 2026-01-01" })).toBeInTheDocument();
			expect(screen.getByLabelText("Valid from")).toHaveValue("2026-01-01");
			await user.clear(screen.getByLabelText("Max HR (bpm)"));
			await user.type(screen.getByLabelText("Max HR (bpm)"), "195");
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			expect(await screen.findByText(/Profile saved; reprocessed 7 activities from 2026-01-01 to 2026-05-31/)).toBeInTheDocument();
			const [[url, init]] = hrZonePuts();
			expect(url).toBe("/autonomics/api/settings/hr-zones/2026-01-01");
			expect(JSON.parse(init.body as string)).toMatchObject({ validFrom: "2026-01-01", maxHrBpm: 195, z1Floor: 95, note: null });
			expect(reprocessBodies()).toEqual([{ from: "2026-01-01", to: "2026-05-31", scope: "activities" }]);
			expect(screen.getByRole("heading", { name: "Add a profile" })).toBeInTheDocument();
			expect(screen.getByLabelText("Valid from")).toHaveValue("");
			expect(posts("/settings/hr-zones")).toHaveLength(0);
		});

		it("refreshes what reads activities once the reprocess succeeds", async () => {
			serve();
			const { client, user } = await open();
			for (const key of ["summary", "weekly", "runs", "strength"]) {
				client.setQueryData([key, "a", "b"], {});
			}

			await screen.findByRole("table");
			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			await screen.findByText(/Profile saved; reprocessed 7 activities/);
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

		it("adds before the oldest and reprocesses up to the day before it", async () => {
			serve();
			const { user } = await open();
			await screen.findByRole("table");

			await user.type(screen.getByLabelText("Valid from"), "2025-03-10");
			await user.type(screen.getByLabelText("Max HR (bpm)"), "190");
			await user.type(screen.getByLabelText("Resting HR (bpm)"), "50");
			await user.click(screen.getByRole("button", { name: "Add profile" }));

			await screen.findByText(/Profile saved; reprocessed 7 activities from 2025-03-10 to 2025-12-31/);
			expect(reprocessBodies()).toEqual([{ from: "2025-03-10", to: "2025-12-31", scope: "activities" }]);
		});

		it("keeps the saved profile when the reprocess fails and Retry re-sends the same range", async () => {
			let failing = true;
			serve((input, init) => {
				if (init?.method === "POST" && String(input).endsWith("/reprocess") && failing) {
					return new Response(JSON.stringify({ title: "Boom" }), { status: 500 });
				}

				return undefined;
			});
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			expect(await screen.findByText("Profile saved; reprocess failed: Boom")).toBeInTheDocument();
			expect(screen.getByRole("heading", { name: "Add a profile" })).toBeInTheDocument();
			expect(screen.getAllByRole("row")).toHaveLength(3);
			expect(hrZonePuts()).toHaveLength(1);

			failing = false;
			await user.click(screen.getByRole("button", { name: "Retry" }));

			expect(await screen.findByText(/Profile saved; reprocessed 7 activities from 2026-01-01 to 2026-05-31/)).toBeInTheDocument();
			expect(screen.queryByText(/reprocess failed/)).not.toBeInTheDocument();
			expect(hrZonePuts()).toHaveLength(1);
			const bodies = reprocessBodies();
			expect(bodies).toHaveLength(2);
			expect(bodies[1]).toEqual(bodies[0]);
		});

		it("clears a failed reprocess when the next save starts", async () => {
			serve((input, init) => (init?.method === "POST" && String(input).endsWith("/reprocess") ? new Response(JSON.stringify({ title: "Boom" }), { status: 500 }) : undefined));
			const { user } = await open();
			await screen.findByRole("table");
			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));
			await screen.findByText("Profile saved; reprocess failed: Boom");

			await user.click(screen.getByRole("button", { name: "Add profile" }));

			expect(screen.queryByText(/reprocess failed/)).not.toBeInTheDocument();
			expect(reprocessBodies()).toHaveLength(1);
		});

		it("shows a 404 on replace as a form alert and does not reprocess", async () => {
			serve((input, init) => (init?.method === "PUT" && String(input).includes("/hr-zones/") ? new Response(JSON.stringify({ title: "No profile is valid from 2026-01-01." }), { status: 404 }) : undefined));
			const { user } = await open();
			await screen.findByRole("table");

			await user.click(screen.getByRole("button", { name: "Edit 2026-01-01" }));
			await user.click(screen.getByRole("button", { name: "Save changes" }));

			expect(await screen.findByText("Save failed: No profile is valid from 2026-01-01.")).toBeInTheDocument();
			expect(reprocessBodies()).toEqual([]);
			expect(screen.getByRole("heading", { name: "Edit the profile valid from 2026-01-01" })).toBeInTheDocument();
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

		it("offers a full reprocess after a rules save and reports its outcome", async () => {
			const { user } = await open();

			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			await user.click(screen.getByRole("button", { name: "Save" }));

			expect(await screen.findByText("Run rules apply after a reprocess")).toBeInTheDocument();
			expect(reprocessBodies()).toHaveLength(0);
			await user.click(screen.getAllByRole("button", { name: "Reprocess activities" })[0]);

			expect(await screen.findByText("Reprocessed 42 activities")).toBeInTheDocument();
			expect(reprocessBodies()).toEqual([{ from: null, to: null, scope: "activities" }]);
		});

		it("clears the earlier reprocess result when the rules are saved again", async () => {
			const { user } = await open();
			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			await user.click(screen.getByRole("button", { name: "Save" }));
			await user.click((await screen.findAllByRole("button", { name: "Reprocess activities" }))[0]);
			await screen.findByText("Reprocessed 42 activities");

			await user.click(screen.getByRole("button", { name: "Move rule 2 up" }));
			await user.click(screen.getByRole("button", { name: "Save" }));

			await screen.findByText("Run rules apply after a reprocess");
			expect(screen.queryByText(/^Reprocessed \d+ activities/)).not.toBeInTheDocument();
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
			await screen.findByText("Run rules apply after a reprocess");
			vi.mocked(fetch).mockImplementation(async (input, init) => (init?.method === "POST" ? new Response(JSON.stringify({ title: "Garmin is busy." }), { status: 503 }) : read(input, twoRules)));

			await user.click(screen.getAllByRole("button", { name: "Reprocess activities" })[0]);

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
});
