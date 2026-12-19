/** Registers the Workbox service worker in production builds outside the visual harness. */
export function registerServiceWorker(): void {
	if (!import.meta.env.PROD || import.meta.env.VITE_DISABLE_SW === "1" || typeof navigator === "undefined" || !("serviceWorker" in navigator)) {
		return;
	}

	const base = import.meta.env.BASE_URL;
	void navigator.serviceWorker.register(`${base}sw.js`, { scope: base }).catch(() => {
		// Registration failures (e.g. untrusted cert, private browsing) leave the app working online without offline caching.
	});
}
