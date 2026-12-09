import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import type { RunClassificationRule, SettingsDto } from "../api/types";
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

function puts(): RequestInit[] {
	return vi
		.mocked(fetch)
		.mock.calls.filter((call) => call[1]?.method === "PUT")
		.map((call) => call[1] ?? {});
}

function putBody(): unknown {
	return JSON.parse(puts()[0].body as string);
}

describe("SettingsPage", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (_input, init) => {
			if (init?.method === "PUT") {
				return new Response(init.body as string);
			}

			return new Response(JSON.stringify(loaded));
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

	it("shows every throttle setting and target in a labelled number input, Save disabled while pristine", async () => {
		await open();

		expect(screen.getByRole("group", { name: "Readiness Throttle" })).toBeInTheDocument();
		expect(screen.getByRole("group", { name: "Personal targets" })).toBeInTheDocument();
		expect(screen.getByLabelText("Baseline window (days)")).toHaveValue(60);
		expect(screen.getByLabelText("Baseline window (days)")).toHaveAttribute("step", "1");
		expect(screen.getByLabelText("HRV threshold (SD below baseline)")).toHaveAttribute("step", "any");
		expect(screen.getByLabelText("Weight band low (kg)")).toHaveValue(70.5);
		expect(screen.getByLabelText("Lean mass floor (kg)")).toHaveValue(null);
		expect(screen.getAllByRole("spinbutton")).toHaveLength(14);
		expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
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
		expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
	});

	it("puts a 400 on the field it names, stripping the model binder's prefix", async () => {
		vi.mocked(fetch).mockImplementation(async (_input, init) =>
			init?.method === "PUT" ? new Response(JSON.stringify({ title: "One or more validation errors occurred.", errors: { "$.throttle.baselineDays": ["Must be 7 to 365."] } }), { status: 400 }) : new Response(JSON.stringify(loaded)),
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
		vi.mocked(fetch).mockImplementation(async (_input, init) =>
			init?.method === "PUT"
				? new Response(JSON.stringify({ title: "Invalid", errors: { "throttle.minimumSignals": ["Too many."], "runClassification.rules[0].name": ["Required."] } }), { status: 400 })
				: new Response(JSON.stringify(loaded)),
		);
		const { user } = await open();

		await user.type(screen.getByLabelText("Signals needed for a verdict"), "0");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("alert")).toHaveTextContent("Save failed: runClassification.rules[0].name: Required.");
		expect(screen.getByLabelText("Signals needed for a verdict")).toHaveAccessibleDescription("Too many.");
	});

	it("names the title of any other failure", async () => {
		vi.mocked(fetch).mockImplementation(async (_input, init) => (init?.method === "PUT" ? new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }) : new Response(JSON.stringify(loaded))));
		const { user } = await open();

		await user.type(screen.getByLabelText("Weight band high (kg)"), "1");
		await user.click(screen.getByRole("button", { name: "Save" }));

		expect(await screen.findByRole("alert")).toHaveTextContent("Save failed: No database is configured.");
	});

	it("names the HTTP status when the failure has no title", async () => {
		vi.mocked(fetch).mockImplementation(async (_input, init) => (init?.method === "PUT" ? new Response("", { status: 502 }) : new Response(JSON.stringify(loaded))));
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
});
