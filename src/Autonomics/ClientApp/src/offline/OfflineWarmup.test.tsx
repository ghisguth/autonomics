import { QueryClient, onlineManager } from "@tanstack/react-query";
import { persistQueryClientSave, type AsyncStorage } from "@tanstack/query-persist-client-core";
import { act, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { StatusResponse } from "../api/types";
import { createQueryClient, queryKeys } from "../api/queries";
import { reportServerReachable } from "./useOnlineStatus";

const memoryStore = new Map<string, string>();
const memoryStorage: AsyncStorage<string> = {
	getItem: async (key) => memoryStore.get(key) ?? null,
	setItem: async (key, value) => {
		memoryStore.set(key, value);
	},
	removeItem: async (key) => {
		memoryStore.delete(key);
	},
};

const prefetchDefaultsMock = vi.hoisted(() => vi.fn<(client: QueryClient, today: string) => Promise<void>>(async () => {}));

vi.mock("./prefetchDefaults", () => ({
	prefetchDefaults: prefetchDefaultsMock,
}));

vi.mock("./queryPersistence", async (importOriginal) => {
	const actual = await importOriginal<typeof import("./queryPersistence")>();
	return {
		...actual,
		createQueryPersister: () => actual.createQueryPersister(memoryStorage, 0),
	};
});

import App from "../App";
import { createQueryPersister } from "./queryPersistence";

const baseStatus: StatusResponse = {
	application: "Autonomics",
	version: "1.0.0+test",
	commit: null,
	environment: "Production",
	serverTimeUtc: "2026-12-19T12:00:00Z",
	database: "reachable",
	blobDatabase: "reachable",
	timeZone: "America/Los_Angeles",
	today: "2026-12-19",
	nextScheduledSyncAt: "2026-12-19T23:00:00.000Z",
};

async function seedStaleStatus(status: StatusResponse = baseStatus): Promise<void> {
	const seedClient = createQueryClient(false);
	seedClient.setQueryData(queryKeys.status(), status, { updatedAt: Date.now() - 120_000 });
	await persistQueryClientSave({
		queryClient: seedClient,
		persister: createQueryPersister(memoryStorage, 0),
		buster: status.version,
	});
}

function deferred<T>() {
	let resolve!: (value: T) => void;
	let reject!: (reason?: unknown) => void;
	const promise = new Promise<T>((res, rej) => {
		resolve = res;
		reject = rej;
	});
	return { promise, resolve, reject };
}

function nonStatusResponse(path: string): Response {
	if (path === "/autonomics/api/auth/garmin/status") {
		return new Response(JSON.stringify({ status: "connected", updatedAt: "2026-12-19T11:00:00Z", lastError: null }));
	}
	if (path === "/autonomics/api/settings") {
		return new Response("{}", { status: 503 });
	}
	return new Response(JSON.stringify([]));
}

describe("OfflineWarmup", () => {
	beforeEach(async () => {
		memoryStore.clear();
		prefetchDefaultsMock.mockClear();
		reportServerReachable();
		history.pushState(null, "", "/autonomics/settings");
		await seedStaleStatus();
	});

	afterEach(() => {
		reportServerReachable();
		vi.restoreAllMocks();
	});

	it("waits for a live /api/status success after a rejecting TypeError on cold start", async () => {
		let liveOnline = false;
		const statusCalls: string[] = [];
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const path = String(input).split("?")[0];
			if (path === "/autonomics/api/status") {
				statusCalls.push(path);
				if (!liveOnline) {
					throw new TypeError("Failed to fetch");
				}
				return new Response(JSON.stringify({ ...baseStatus, today: "2026-12-20" }));
			}
			return nonStatusResponse(path);
		});

		render(<App />);

		await screen.findByRole("heading", { level: 1, name: "Settings" });
		await waitFor(() => expect(statusCalls.length).toBeGreaterThanOrEqual(1));
		await waitFor(() => expect(onlineManager.isOnline()).toBe(false));
		await act(async () => {
			await new Promise((resolve) => setTimeout(resolve, 20));
		});

		expect(prefetchDefaultsMock).not.toHaveBeenCalled();

		liveOnline = true;
		await act(async () => {
			reportServerReachable();
		});

		await waitFor(() => expect(prefetchDefaultsMock).toHaveBeenCalledTimes(1));
		expect(prefetchDefaultsMock).toHaveBeenCalledWith(expect.any(QueryClient), "2026-12-20");
	});

	it("does not warm defaults when /api/status returns HTTP 503 even though the fetch settled after mount", async () => {
		const secondFailure = deferred<Response>();
		let statusCalls = 0;
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const path = String(input).split("?")[0];
			if (path === "/autonomics/api/status") {
				statusCalls += 1;
				if (statusCalls === 1) {
					return new Response(JSON.stringify({ title: "DB down" }), { status: 503 });
				}
				return secondFailure.promise;
			}
			return nonStatusResponse(path);
		});

		render(<App />);

		await screen.findByRole("heading", { level: 1, name: "Settings" });
		await waitFor(() => expect(statusCalls).toBe(2), { timeout: 3000 });
		expect(prefetchDefaultsMock).not.toHaveBeenCalled();

		await act(async () => {
			secondFailure.resolve(new Response(JSON.stringify({ title: "DB down" }), { status: 503 }));
			await new Promise((resolve) => setTimeout(resolve, 20));
		});

		expect(onlineManager.isOnline()).toBe(true);
		expect(prefetchDefaultsMock).not.toHaveBeenCalled();
	});

	it("warms defaults once only after a live /api/status succeeds on cold start", async () => {
		const liveStatus = deferred<Response>();
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const path = String(input).split("?")[0];
			if (path === "/autonomics/api/status") {
				return liveStatus.promise;
			}
			return nonStatusResponse(path);
		});

		render(<App />);

		await screen.findByRole("heading", { level: 1, name: "Settings" });
		await act(async () => {
			await new Promise((resolve) => setTimeout(resolve, 20));
		});
		expect(prefetchDefaultsMock).not.toHaveBeenCalled();

		await act(async () => {
			liveStatus.resolve(new Response(JSON.stringify({ ...baseStatus, today: "2026-12-21" })));
		});

		await waitFor(() => expect(prefetchDefaultsMock).toHaveBeenCalledTimes(1));
		expect(prefetchDefaultsMock).toHaveBeenCalledWith(expect.any(QueryClient), "2026-12-21");
	});
});
