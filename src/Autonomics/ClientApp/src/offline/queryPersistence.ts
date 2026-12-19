import { createAsyncStoragePersister } from "@tanstack/query-async-storage-persister";
import { persistQueryClientRestore, persistQueryClientSave, persistQueryClientSubscribe, type AsyncStorage, type Persister } from "@tanstack/query-persist-client-core";
import type { QueryClient } from "@tanstack/react-query";
import { del, get, set } from "idb-keyval";
import type { StatusResponse } from "../api/types";

/** 30 days in ms. Enforced on restore only; never pass as `gcTime` (exceeds 32-bit `setTimeout` max). */
export const QUERY_CACHE_MAX_AGE_MS = 30 * 24 * 60 * 60 * 1000;

const QUERY_CACHE_KEY = "autonomics-query-cache";

/** Async key/value storage backed by IndexedDB (`idb-keyval`). */
export function createIdbStorage(): AsyncStorage<string> {
	return {
		getItem: (key) => get<string>(key),
		setItem: (key, value) => set(key, value),
		removeItem: (key) => del(key),
	};
}

/** Creates the query persister backed by the given async storage (IndexedDB by default). */
export function createQueryPersister(storage: AsyncStorage<string> = createIdbStorage(), throttleTime = 0): Persister {
	return createAsyncStoragePersister({
		storage,
		key: QUERY_CACHE_KEY,
		throttleTime,
	});
}

/** Restores persisted queries (if younger than 30 days) without needing a live `/api/status` first. Returns the stored version buster, or `null`. */
export async function restorePersistedQueries(queryClient: QueryClient, persister: Persister): Promise<string | null> {
	const existing = await persister.restoreClient();
	if (!existing) {
		return null;
	}

	const storedBuster = existing.buster || null;
	await persistQueryClientRestore({
		queryClient,
		persister,
		maxAge: QUERY_CACHE_MAX_AGE_MS,
		buster: existing.buster,
	});

	// If restore removed an expired cache, report no buster.
	const after = await persister.restoreClient();
	return after ? storedBuster : null;
}

/**
 * Compares the live `/api/status` version with the stored buster. When they differ, drops every cached query except
 * `["status"]`, replaces the persisted cache under the new version, and returns `true` so callers can re-warm defaults.
 */
export async function reconcileCacheBuster(queryClient: QueryClient, persister: Persister, liveVersion: string, storedBuster: string | null): Promise<boolean> {
	if (storedBuster === null || storedBuster === liveVersion) {
		return false;
	}

	queryClient.removeQueries({ predicate: (query) => query.queryKey[0] !== "status" });
	await persister.removeClient();
	await persistQueryClientSave({ queryClient, persister, buster: liveVersion });
	return true;
}

export interface PersistenceHandle {
	readonly ready: Promise<string | null>;
	readonly dispose: () => void;
}

/**
 * Restores persisted queries immediately on boot, then persists live updates and reconciles `status.version` whenever
 * a fresh `/api/status` response arrives. Call `onVersionMismatch` to re-run default prefetching after a bust.
 */
export function attachQueryPersistence(queryClient: QueryClient, persister: Persister, onVersionMismatch?: (status: StatusResponse) => void): PersistenceHandle {
	let disposed = false;
	let currentBuster: string | null = null;
	let unsubscribePersist: (() => void) | null = null;
	let unsubscribeStatus: (() => void) | null = null;

	const startPersist = (buster: string) => {
		unsubscribePersist?.();
		unsubscribePersist = persistQueryClientSubscribe({ queryClient, persister, buster });
	};

	const ready = restorePersistedQueries(queryClient, persister)
		.catch(() => null)
		.then((storedBuster) => {
			if (disposed) {
				return storedBuster;
			}

			currentBuster = storedBuster;
			startPersist(currentBuster ?? "");

			unsubscribeStatus = queryClient.getQueryCache().subscribe((event) => {
				if (disposed || event.type !== "updated" || event.action.type !== "success") {
					return;
				}
				if (event.query.queryKey[0] !== "status") {
					return;
				}

				const status = event.query.state.data as StatusResponse | undefined;
				if (!status?.version) {
					return;
				}

				const previous = currentBuster;
				if (previous === status.version) {
					return;
				}

				currentBuster = status.version;
				if (previous === null) {
					startPersist(status.version);
					void persistQueryClientSave({ queryClient, persister, buster: status.version });
					return;
				}

				void reconcileCacheBuster(queryClient, persister, status.version, previous).then((busted) => {
					if (disposed || !busted) {
						return;
					}

					startPersist(status.version);
					onVersionMismatch?.(status);
				});
			});

			return storedBuster;
		});

	return {
		ready,
		dispose: () => {
			disposed = true;
			unsubscribePersist?.();
			unsubscribeStatus?.();
		},
	};
}
