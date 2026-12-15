import { render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import App from "./App";
import { createQueryClient } from "./api/queries";
import type { StatusResponse } from "./api/types";

// The Settings chunk stays pending until the test releases it, so the route renders under a suspended lazy import.
const chunk = vi.hoisted(() => {
	let release!: () => void;
	const pending = new Promise<void>((resolve) => {
		release = resolve;
	});
	return { pending, release };
});

vi.mock("./settings/SettingsPage", async () => {
	await chunk.pending;
	return vi.importActual("./settings/SettingsPage");
});

const status: StatusResponse = {
	application: "Autonomics",
	version: "1.0.0+test",
	commit: null,
	environment: "Development",
	serverTimeUtc: "2026-12-08T12:00:00Z",
	database: "reachable",
	blobDatabase: "notConfigured",
	timeZone: "America/Los_Angeles",
	today: "2026-12-08",
	nextScheduledSyncAt: "2026-11-18T23:00:00.000Z",
};

describe("App lazy route", () => {
	beforeEach(() => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const url = String(input);
			const path = url.split("?")[0];
			const bodies: Record<string, unknown> = {
				"/autonomics/api/status": status,
				"/autonomics/api/auth/garmin/status": { status: "connected", updatedAt: "2026-12-08T11:00:00Z", lastError: null },
			};
			return new Response(JSON.stringify(bodies[path] ?? []));
		});
	});
	afterEach(() => {
		chunk.release();
		vi.restoreAllMocks();
	});

	it("keeps the header and nav while a lazy page chunk loads", async () => {
		history.pushState(null, "", "/autonomics/settings");
		render(<App client={createQueryClient(false)} />);

		// Wait for the shell (TimeZoneGate resolved), not for the page: with the boundary above the shell the header never appears.
		expect(await screen.findByText("Autonomics")).toBeInTheDocument();
		expect(screen.getByRole("navigation", { name: "Views" })).toBeInTheDocument();
		expect(screen.getByRole("link", { name: "Dashboard" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Sync now" })).toBeInTheDocument();
		expect(screen.getByText("Loading…")).toBeInTheDocument();

		chunk.release();
		expect(await screen.findByRole("heading", { level: 1, name: "Settings" })).toBeInTheDocument();
		expect(screen.queryByText("Loading…")).not.toBeInTheDocument();
	});
});
