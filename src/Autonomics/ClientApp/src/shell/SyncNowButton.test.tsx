import { QueryClient } from "@tanstack/react-query";
import { act, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import type { GarminAuthStatusResponse, SyncRunDto } from "../api/types";
import { OFFLINE_TITLE, reportServerReachable, reportServerUnreachable } from "../offline/useOnlineStatus";
import { renderWithProviders } from "../test/renderWithProviders";
import { SyncNowButton } from "./SyncNowButton";
import { answerByPath, authStatus, json, problem, syncRun } from "./testFixtures";

interface Setup {
	auth?: GarminAuthStatusResponse;
	runs?: SyncRunDto[];
	start?: () => Response | Promise<Response>;
}

function mount({ auth = authStatus(), runs = [syncRun()], start = () => json(syncRun({ id: 8, trigger: "manual", status: "running", finishedAt: null }), 202) }: Setup = {}) {
	const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(
		answerByPath({
			"auth/garmin/status": () => json(auth),
			"sync/runs": () => json(runs),
			"sync/garmin": () => start() as Response,
		}),
	);
	const client: QueryClient = createQueryClient(false);
	const invalidate = vi.spyOn(client, "invalidateQueries");
	renderWithProviders(<SyncNowButton />, "/", client);
	return { fetchMock, invalidate };
}

const button = () => screen.getByRole("button", { name: "Sync now" });

describe("SyncNowButton", () => {
	afterEach(() => {
		reportServerReachable();
		vi.restoreAllMocks();
	});

	// Class only: jsdom has no layout; the browser evidence of M1.37 is the proof.
	it("keeps the empty status region mounted and gives a message its own line below sm", () => {
		mount();

		const status = screen.getByRole("status");
		expect(status).toBeEmptyDOMElement();
		expect(status).toHaveClass("max-sm:order-last", "max-sm:basis-full");
		expect(status).toHaveClass("sm:max-w-56", "sm:truncate");
		expect(status).not.toHaveClass("max-w-56");
		expect(status).not.toHaveClass("truncate");
		expect(status.parentElement).toHaveClass("max-sm:contents");
	});

	it("is disabled, with the reason, unless Garmin is connected", async () => {
		mount({ auth: authStatus({ status: "expired" }) });

		await vi.waitFor(() => expect(button()).toHaveAttribute("title", "Log in to Garmin to sync"));
		expect(button()).toBeDisabled();
	});

	it("is disabled while the newest run is running", async () => {
		mount({ runs: [syncRun({ status: "running", finishedAt: null })] });

		await vi.waitFor(() => expect(button()).toHaveAttribute("title", "A sync is running"));
		expect(button()).toBeDisabled();
	});

	it("is enabled when connected and idle", async () => {
		mount();

		await vi.waitFor(() => expect(button()).toBeEnabled());
		expect(button()).toHaveAttribute("title", "Sync now");
	});

	it("starts a manual sync and refreshes the run list on a 202", async () => {
		const { fetchMock, invalidate } = mount();
		await vi.waitFor(() => expect(button()).toBeEnabled());

		await userEvent.setup().click(button());

		expect(await screen.findByRole("status")).toHaveTextContent("Sync started");
		const post = fetchMock.mock.calls.find((call) => call[0] === "/autonomics/api/sync/garmin");
		expect((post?.[1] as RequestInit).method).toBe("POST");
		expect(invalidate.mock.calls.map((call) => JSON.stringify(call[0]?.queryKey))).toContain('["sync-runs"]');
	});

	it("spins and stays disabled while the request is pending", async () => {
		let release: (response: Response) => void = () => undefined;
		mount({ start: () => new Promise<Response>((resolve) => (release = resolve)) });
		await vi.waitFor(() => expect(button()).toBeEnabled());

		await userEvent.setup().click(button());

		await vi.waitFor(() => expect(button()).toBeDisabled());
		expect(button().querySelector("svg")).toHaveClass("animate-spin");
		release(json(syncRun({ status: "running", finishedAt: null }), 202));
		await vi.waitFor(() => expect(button().querySelector("svg")).not.toHaveClass("animate-spin"));
	});

	it.each([
		["CoolingDown", "Sync skipped: Garmin calls are paused after a rate limit, a block or an outage."],
		["Expired", "Sync skipped: Expired"],
		[null, "Sync skipped: no reason was recorded"],
	])("says why a 202 skipped run did not start (%s)", async (error, text) => {
		mount({ start: () => json(syncRun({ id: 9, trigger: "manual", status: "skipped", error }), 202) });
		await vi.waitFor(() => expect(button()).toBeEnabled());

		await userEvent.setup().click(button());

		expect(await screen.findByRole("status")).toHaveTextContent(text);
	});

	it("says a sync is already running on a 409, and refreshes the run list", async () => {
		const { invalidate } = mount({ start: () => json(syncRun({ status: "running", finishedAt: null }), 409) });
		await vi.waitFor(() => expect(button()).toBeEnabled());

		await userEvent.setup().click(button());

		expect(await screen.findByRole("status")).toHaveTextContent("A sync is already running");
		expect(invalidate.mock.calls.map((call) => JSON.stringify(call[0]?.queryKey))).toContain('["sync-runs"]');
	});

	it("reports a failure to start", async () => {
		mount({ start: () => problem(503, "about:blank", "No database is configured.") });
		await vi.waitFor(() => expect(button()).toBeEnabled());

		await userEvent.setup().click(button());

		expect(await screen.findByRole("status")).toHaveTextContent("Sync failed to start: No database is configured.");
	});

	it("is disabled with the offline title when the server cannot be reached", async () => {
		mount();
		await vi.waitFor(() => expect(button()).toBeEnabled());

		act(() => {
			reportServerUnreachable();
		});

		await vi.waitFor(() => expect(button()).toBeDisabled());
		expect(button()).toHaveAttribute("title", OFFLINE_TITLE);
	});
});
