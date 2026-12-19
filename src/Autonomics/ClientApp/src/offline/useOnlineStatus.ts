import { onlineManager } from "@tanstack/react-query";
import { useSyncExternalStore } from "react";

/** Shared tooltip title for every server action disabled while the server cannot be reached. */
export const OFFLINE_TITLE = "needs the home network";

/** Timeout for every API GET request so a hung cellular connection falls back to persisted data promptly. */
export const API_GET_TIMEOUT_MS = 5_000;

/** Interval between background reachability probes while unreachable and the page is visible. */
export const RECHECK_INTERVAL_MS = 60_000;

let reachable = true;
let recheckInFlight = false;
let recheckTimer: ReturnType<typeof setInterval> | null = null;
const listeners = new Set<() => void>();

// Disable TanStack Query's default window online/offline listener so cellular connectivity with an unreachable server never resumes queries.
onlineManager.setEventListener(() => () => {});

function notify(): void {
	for (const listener of listeners) {
		listener();
	}
}

function stopRecheckTimer(): void {
	if (recheckTimer !== null) {
		clearInterval(recheckTimer);
		recheckTimer = null;
	}
}

function isHidden(): boolean {
	return typeof document !== "undefined" && document.visibilityState === "hidden";
}

function isBrowserOffline(): boolean {
	return typeof navigator !== "undefined" && !navigator.onLine;
}

function syncRecheckTimer(): void {
	if (reachable || listeners.size === 0 || isHidden() || isBrowserOffline()) {
		stopRecheckTimer();
		return;
	}

	if (recheckTimer === null) {
		recheckTimer = setInterval(() => {
			void recheckServer();
		}, RECHECK_INTERVAL_MS);
	}
}

/** Sends at most one lightweight `GET /api/status` probe while unreachable and visible. */
async function recheckServer(): Promise<void> {
	if (reachable || isHidden() || recheckInFlight) {
		return;
	}

	recheckInFlight = true;
	const controller = new AbortController();
	let timer: ReturnType<typeof setTimeout> | undefined;
	const timeoutError = new DOMException("The operation timed out.", "TimeoutError");
	const timeoutPromise = new Promise<never>((_, reject) => {
		timer = setTimeout(() => {
			controller.abort(timeoutError);
			reject(timeoutError);
		}, API_GET_TIMEOUT_MS);
	});
	try {
		const fetchPromise = fetch(`${import.meta.env.BASE_URL}api/status`, { signal: controller.signal });
		fetchPromise.catch(() => {});
		const response = await Promise.race([fetchPromise, timeoutPromise]);
		if (response.ok) {
			reportServerReachable();
		}
	} catch {
		// Still unreachable: stay offline until a later probe or request succeeds.
	} finally {
		clearTimeout(timer);
		recheckInFlight = false;
	}
}

function getSnapshot(): boolean {
	if (isBrowserOffline()) {
		return false;
	}

	return reachable;
}

/** Marks the server reachable after an API request succeeds and resumes TanStack Query. */
export function reportServerReachable(): void {
	const wasReachable = reachable;
	reachable = true;
	stopRecheckTimer();
	onlineManager.setOnline(true);
	if (!wasReachable) {
		notify();
	}
}

/** Marks the server unreachable after a network error, timeout, or browser offline event and pauses TanStack Query. */
export function reportServerUnreachable(): void {
	const wasReachable = reachable;
	reachable = false;
	onlineManager.setOnline(false);
	syncRecheckTimer();
	if (wasReachable) {
		notify();
	}
}

const onWindowOffline = () => {
	reportServerUnreachable();
};

const onWindowOnline = () => {
	if (getSnapshot()) {
		notify();
		return;
	}

	// Browser regained connectivity (e.g. cellular), so verify the server actually answers before going online.
	syncRecheckTimer();
	void recheckServer();
};

const onWindowFocus = () => {
	void recheckServer();
};

const onVisibilityChange = () => {
	if (isHidden()) {
		stopRecheckTimer();
		return;
	}

	syncRecheckTimer();
	void recheckServer();
};

function attachDomListeners(): void {
	if (typeof window === "undefined") {
		return;
	}

	window.addEventListener("offline", onWindowOffline);
	window.addEventListener("online", onWindowOnline);
	window.addEventListener("focus", onWindowFocus);
	document.addEventListener("visibilitychange", onVisibilityChange);
}

function detachDomListeners(): void {
	if (typeof window === "undefined") {
		return;
	}

	window.removeEventListener("offline", onWindowOffline);
	window.removeEventListener("online", onWindowOnline);
	window.removeEventListener("focus", onWindowFocus);
	document.removeEventListener("visibilitychange", onVisibilityChange);
}

function subscribe(listener: () => void): () => void {
	if (listeners.size === 0) {
		attachDomListeners();
	}

	listeners.add(listener);
	syncRecheckTimer();

	return () => {
		listeners.delete(listener);
		if (listeners.size === 0) {
			detachDomListeners();
			stopRecheckTimer();
		}
	};
}

/** Returns `true` when the browser is online and the server is reachable, `false` otherwise. */
export function useOnlineStatus(): boolean {
	return useSyncExternalStore(subscribe, getSnapshot, () => true);
}
