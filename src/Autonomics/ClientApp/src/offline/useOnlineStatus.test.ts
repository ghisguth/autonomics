import { onlineManager } from "@tanstack/react-query";
import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { fetchStatus } from "../api/client";
import { API_GET_TIMEOUT_MS, RECHECK_INTERVAL_MS, reportServerReachable, useOnlineStatus } from "./useOnlineStatus";

function setVisibility(state: DocumentVisibilityState): void {
	Object.defineProperty(document, "visibilityState", { value: state, configurable: true });
}

describe("useOnlineStatus (server reachability)", () => {
	beforeEach(() => {
		Object.defineProperty(navigator, "onLine", { value: true, configurable: true });
		setVisibility("visible");
		reportServerReachable();
	});

	afterEach(() => {
		reportServerReachable();
		Object.defineProperty(navigator, "onLine", { value: true, configurable: true });
		setVisibility("visible");
		vi.useRealTimers();
		vi.restoreAllMocks();
	});

	it("turns offline when an API fetch rejects with TypeError even while navigator.onLine is true, and recovers on next success", async () => {
		const { result } = renderHook(() => useOnlineStatus());
		expect(result.current).toBe(true);
		expect(onlineManager.isOnline()).toBe(true);

		vi.spyOn(globalThis, "fetch").mockRejectedValueOnce(new TypeError("Failed to fetch"));
		await act(async () => {
			await expect(fetchStatus()).rejects.toThrow(TypeError);
		});

		expect(result.current).toBe(false);
		expect(onlineManager.isOnline()).toBe(false);

		vi.spyOn(globalThis, "fetch").mockResolvedValueOnce(new Response(JSON.stringify({ ok: true }), { status: 200 }));
		await act(async () => {
			await fetchStatus();
		});

		expect(result.current).toBe(true);
		expect(onlineManager.isOnline()).toBe(true);
	});

	it("stays online when the server responds with an HTTP error status", async () => {
		const { result } = renderHook(() => useOnlineStatus());
		vi.spyOn(globalThis, "fetch").mockResolvedValueOnce(new Response(JSON.stringify({ title: "DB down" }), { status: 503 }));

		await act(async () => {
			await expect(fetchStatus()).rejects.toThrow();
		});

		expect(result.current).toBe(true);
		expect(onlineManager.isOnline()).toBe(true);
	});

	it("times out a hung GET after 5 s with fake timers and marks the server offline", async () => {
		vi.useFakeTimers();
		const { result } = renderHook(() => useOnlineStatus());
		vi.spyOn(globalThis, "fetch").mockImplementation(() => new Promise<Response>(() => {}));

		const pending = fetchStatus();
		const rejection = expect(pending).rejects.toMatchObject({ name: "TimeoutError" });
		await act(async () => {
			await vi.advanceTimersByTimeAsync(API_GET_TIMEOUT_MS);
		});
		await rejection;

		expect(result.current).toBe(false);
		expect(onlineManager.isOnline()).toBe(false);
	});

	it("does not mark the server offline when a caller aborts a hung GET before the 5 s timeout", async () => {
		vi.useFakeTimers();
		const { result } = renderHook(() => useOnlineStatus());
		vi.spyOn(globalThis, "fetch").mockImplementation(() => new Promise<Response>(() => {}));
		const caller = new AbortController();

		const pending = fetchStatus(caller.signal);
		const rejection = expect(pending).rejects.toMatchObject({ name: "AbortError" });
		caller.abort();
		await rejection;
		await act(async () => {
			await vi.advanceTimersByTimeAsync(API_GET_TIMEOUT_MS + 1000);
		});

		expect(result.current).toBe(true);
		expect(onlineManager.isOnline()).toBe(true);
	});

	it("re-checks on visibilitychange when visible and skips re-checks while hidden", async () => {
		const { result } = renderHook(() => useOnlineStatus());
		const fetchMock = vi.spyOn(globalThis, "fetch").mockRejectedValueOnce(new TypeError("Network down"));
		await act(async () => {
			await expect(fetchStatus()).rejects.toThrow(TypeError);
		});
		expect(result.current).toBe(false);
		fetchMock.mockClear();

		setVisibility("hidden");
		fetchMock.mockResolvedValue(new Response(JSON.stringify({ ok: true }), { status: 200 }));
		await act(async () => {
			document.dispatchEvent(new Event("visibilitychange"));
			window.dispatchEvent(new Event("focus"));
			window.dispatchEvent(new Event("online"));
			await Promise.resolve();
		});
		expect(fetchMock).not.toHaveBeenCalled();
		expect(result.current).toBe(false);

		setVisibility("visible");
		await act(async () => {
			document.dispatchEvent(new Event("visibilitychange"));
			await Promise.resolve();
		});
		expect(fetchMock).toHaveBeenCalledTimes(1);
		expect(fetchMock).toHaveBeenCalledWith("/autonomics/api/status", expect.anything());
		expect(result.current).toBe(true);
		expect(onlineManager.isOnline()).toBe(true);
	});

	it("polls at most every 60 s while unreachable and visible, with one request in flight", async () => {
		vi.useFakeTimers();
		const { result } = renderHook(() => useOnlineStatus());
		const fetchMock = vi.spyOn(globalThis, "fetch").mockRejectedValueOnce(new TypeError("Network down"));
		await act(async () => {
			await expect(fetchStatus()).rejects.toThrow(TypeError);
		});
		expect(result.current).toBe(false);
		fetchMock.mockClear();

		let release!: (value: Response) => void;
		fetchMock.mockImplementation(() => new Promise<Response>((resolve) => (release = resolve)));
		await act(async () => {
			await vi.advanceTimersByTimeAsync(RECHECK_INTERVAL_MS);
		});
		expect(fetchMock).toHaveBeenCalledTimes(1);

		await act(async () => {
			window.dispatchEvent(new Event("focus"));
		});
		expect(fetchMock).toHaveBeenCalledTimes(1);

		await act(async () => {
			release(new Response(JSON.stringify({ ok: true }), { status: 200 }));
			await Promise.resolve();
		});
		expect(result.current).toBe(true);
	});

	it("reports offline immediately when navigator.onLine is already false without an offline event", () => {
		Object.defineProperty(navigator, "onLine", { value: false, configurable: true });
		const { result } = renderHook(() => useOnlineStatus());

		expect(result.current).toBe(false);
	});

	it("handles navigator.onLine false, offline events, and non-OK probe responses without flipping online", async () => {
		const { result } = renderHook(() => useOnlineStatus());

		await act(async () => {
			Object.defineProperty(navigator, "onLine", { value: false, configurable: true });
			window.dispatchEvent(new Event("offline"));
		});
		expect(result.current).toBe(false);
		expect(onlineManager.isOnline()).toBe(false);

		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValueOnce(new Response("", { status: 503 }));
		await act(async () => {
			Object.defineProperty(navigator, "onLine", { value: true, configurable: true });
			window.dispatchEvent(new Event("online"));
			await Promise.resolve();
		});
		expect(fetchMock).toHaveBeenCalledTimes(1);
		expect(result.current).toBe(false);
		expect(onlineManager.isOnline()).toBe(false);
	});

	it("skips the 60 s re-check timer while navigator.onLine is false and resumes it when online fires with a failing probe", async () => {
		vi.useFakeTimers();
		const { result } = renderHook(() => useOnlineStatus());
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("", { status: 503 }));

		await act(async () => {
			Object.defineProperty(navigator, "onLine", { value: false, configurable: true });
			window.dispatchEvent(new Event("offline"));
		});
		expect(result.current).toBe(false);

		await act(async () => {
			await vi.advanceTimersByTimeAsync(RECHECK_INTERVAL_MS * 2);
		});
		expect(fetchMock).not.toHaveBeenCalled();

		await act(async () => {
			Object.defineProperty(navigator, "onLine", { value: true, configurable: true });
			window.dispatchEvent(new Event("online"));
			await Promise.resolve();
		});
		expect(fetchMock).toHaveBeenCalledTimes(1);
		expect(result.current).toBe(false);

		await act(async () => {
			await vi.advanceTimersByTimeAsync(RECHECK_INTERVAL_MS);
		});
		expect(fetchMock).toHaveBeenCalledTimes(2);
		expect(result.current).toBe(false);
	});
});
