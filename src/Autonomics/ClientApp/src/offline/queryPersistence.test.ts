import type { AsyncStorage } from "@tanstack/query-persist-client-core";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueryClient, queryKeys } from "../api/queries";
import type { StatusResponse } from "../api/types";
import { attachQueryPersistence, createQueryPersister, QUERY_CACHE_MAX_AGE_MS, reconcileCacheBuster, restorePersistedQueries } from "./queryPersistence";

function memoryStorage(): AsyncStorage<string> & { store: Map<string, string> } {
	const store = new Map<string, string>();
	return {
		store,
		getItem: async (key) => store.get(key) ?? null,
		setItem: async (key, value) => {
			store.set(key, value);
		},
		removeItem: async (key) => {
			store.delete(key);
		},
	};
}

function makeStatus(version: string): StatusResponse {
	return {
		application: "Autonomics",
		version,
		commit: null,
		environment: "Production",
		serverTimeUtc: "2026-12-18T12:00:00Z",
		database: "reachable",
		blobDatabase: "reachable",
		timeZone: "America/Los_Angeles",
		today: "2026-12-18",
		nextScheduledSyncAt: "2026-12-18T17:00:00Z",
	};
}

describe("queryPersistence", () => {
	afterEach(() => {
		vi.useRealTimers();
	});

	it("configures createQueryClient with gcTime Infinity to avoid 32-bit setTimeout overflow", () => {
		const client = createQueryClient(false);
		expect(client.getDefaultOptions().queries?.gcTime).toBe(Infinity);
		expect(QUERY_CACHE_MAX_AGE_MS).toBe(30 * 24 * 60 * 60 * 1000);
	});

	it("persists online fetches and restores them with their original dataUpdatedAt timestamp", async () => {
		const storage = memoryStorage();
		const persister = createQueryPersister(storage, 0);
		const writer = createQueryClient(false);
		const handle = attachQueryPersistence(writer, persister);
		await handle.ready;

		const fetchedAt = new Date("2026-12-18T08:15:00Z").getTime();
		writer.setQueryData(queryKeys.status(), makeStatus("1.0.0"), { updatedAt: fetchedAt });
		writer.setQueryData(queryKeys.hypotheses(), { tests: [] }, { updatedAt: fetchedAt });
		await vi.waitFor(() => expect(storage.store.size).toBe(1));
		handle.dispose();

		const reader = createQueryClient(false);
		const buster = await restorePersistedQueries(reader, persister);

		expect(buster).toBe("1.0.0");
		expect(reader.getQueryData<StatusResponse>(queryKeys.status())?.version).toBe("1.0.0");
		expect(reader.getQueryState(queryKeys.hypotheses())?.dataUpdatedAt).toBe(fetchedAt);
	});

	it("discards persisted data older than 30 days on restore", async () => {
		vi.useFakeTimers();
		vi.setSystemTime(new Date("2026-12-18T12:00:00Z"));
		const storage = memoryStorage();
		const persister = createQueryPersister(storage, 0);
		const writer = createQueryClient(false);
		const handle = attachQueryPersistence(writer, persister);
		await handle.ready;

		writer.setQueryData(queryKeys.status(), makeStatus("1.0.0"));
		await vi.waitFor(async () => expect((await persister.restoreClient())?.buster).toBe("1.0.0"));
		handle.dispose();

		vi.setSystemTime(Date.now() + QUERY_CACHE_MAX_AGE_MS + 1000);
		const reader = createQueryClient(false);
		const buster = await restorePersistedQueries(reader, persister);

		expect(buster).toBeNull();
		expect(reader.getQueryData(queryKeys.status())).toBeUndefined();
		expect(storage.store.size).toBe(0);
	});

	it("drops cached queries other than status when a live status reports a different version", async () => {
		const storage = memoryStorage();
		const persister = createQueryPersister(storage, 0);
		const writer = createQueryClient(false);
		const writerHandle = attachQueryPersistence(writer, persister);
		await writerHandle.ready;

		writer.setQueryData(queryKeys.status(), makeStatus("1.0.0"));
		writer.setQueryData(queryKeys.hypotheses(), { tests: [{ id: "old" }] });
		writer.setQueryData(queryKeys.settings(), { old: true });
		await vi.waitFor(() => expect(storage.store.size).toBe(1));
		writerHandle.dispose();

		const onMismatch = vi.fn();
		const reader = createQueryClient(false);
		const readerHandle = attachQueryPersistence(reader, persister, onMismatch);
		await readerHandle.ready;
		expect(reader.getQueryData(queryKeys.hypotheses())).toEqual({ tests: [{ id: "old" }] });

		reader.setQueryData(queryKeys.status(), makeStatus("2.0.0"));
		await vi.waitFor(() => expect(onMismatch).toHaveBeenCalledTimes(1));

		expect(reader.getQueryData<StatusResponse>(queryKeys.status())?.version).toBe("2.0.0");
		expect(reader.getQueryData(queryKeys.hypotheses())).toBeUndefined();
		expect(reader.getQueryData(queryKeys.settings())).toBeUndefined();
		const saved = await persister.restoreClient();
		expect(saved?.buster).toBe("2.0.0");
		readerHandle.dispose();
	});

	it("reconcileCacheBuster keeps data when versions match or stored buster is null", async () => {
		const storage = memoryStorage();
		const persister = createQueryPersister(storage, 0);
		const client = createQueryClient(false);
		client.setQueryData(queryKeys.hypotheses(), { kept: true });

		expect(await reconcileCacheBuster(client, persister, "1.0.0", "1.0.0")).toBe(false);
		expect(await reconcileCacheBuster(client, persister, "1.0.0", null)).toBe(false);
		expect(client.getQueryData(queryKeys.hypotheses())).toEqual({ kept: true });
	});
});
