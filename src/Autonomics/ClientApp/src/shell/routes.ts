/** One entry per M1 view. M1.13 to M1.17 replace the placeholder page of their route; nothing else changes. */
export interface AppRoute {
	/** Path below the base path; `/` is the dashboard. */
	readonly path: string;
	readonly label: string;
	/** Whether the page reads the date range (the range control is hidden otherwise). */
	readonly usesRange: boolean;
}

export const routes: readonly AppRoute[] = [
	{ path: "/", label: "Dashboard", usesRange: true },
	{ path: "/summary", label: "Summary", usesRange: true },
	{ path: "/runs", label: "Runs", usesRange: true },
	{ path: "/strength", label: "Strength", usesRange: true },
	{ path: "/wellness", label: "Wellness", usesRange: true },
	{ path: "/body", label: "Body", usesRange: true },
	{ path: "/settings", label: "Settings", usesRange: false },
];

/** The router basename: the Vite base path without its trailing slash (`/autonomics`). */
export const routerBasename: string = import.meta.env.BASE_URL.replace(/\/+$/, "");
