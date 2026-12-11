import fs from "node:fs";
import path from "node:path";
import type { BrowserContext } from "@playwright/test";
import { answerApi, API_PREFIX, UnmappedRequestError } from "../fixtures/routes";
import type { Scenario } from "../fixtures/scenarios";

/** The host the SPA is opened on; nothing resolves it, every request is answered by {@link serveFixtures}. */
export const ORIGIN = "http://autonomics.visual";
const BASE_PATH = "/autonomics/";

const contentTypes: Record<string, string> = {
	".html": "text/html; charset=utf-8",
	".js": "text/javascript; charset=utf-8",
	".css": "text/css; charset=utf-8",
	".json": "application/json",
	".svg": "image/svg+xml",
	".png": "image/png",
	".ico": "image/x-icon",
	".woff2": "font/woff2",
	".woff": "font/woff",
	".webmanifest": "application/manifest+json",
};

function distFile(distDir: string, pathname: string): { file: string; type: string } | null {
	const relative = decodeURIComponent(pathname.slice(BASE_PATH.length));
	const candidate = path.resolve(distDir, relative);
	if (relative !== "" && candidate.startsWith(distDir + path.sep) && fs.existsSync(candidate) && fs.statSync(candidate).isFile()) {
		return { file: candidate, type: contentTypes[path.extname(candidate)] ?? "application/octet-stream" };
	}

	// The SPA's history routing: any other page path below the base gets the app.
	return relative === "" || path.extname(relative) === "" ? { file: path.join(distDir, "index.html"), type: contentTypes[".html"] } : null;
}

/**
 * Serves the built SPA from `distDir` and every `/autonomics/api/**` request from the fixtures of `scenario`. A request nothing can
 * answer (an unmapped API path or query, a missing file, another origin) is answered 501 and its message is collected
 * in the returned list; the test fails on a non-empty list, so no real API or network is ever reached.
 */
export async function serveFixtures(context: BrowserContext, distDir: string, scenario: Scenario): Promise<string[]> {
	const unmapped: string[] = [];
	await context.route("**/*", async (route) => {
		const request = route.request();
		const url = new URL(request.url());
		try {
			if (url.origin !== ORIGIN) {
				throw new UnmappedRequestError(request.method(), request.url());
			}

			if (url.pathname.startsWith(API_PREFIX)) {
				const answer = answerApi(request.method(), url, scenario);
				await route.fulfill({ status: answer.status, contentType: "application/json", body: JSON.stringify(answer.body) });
				return;
			}

			const served = url.pathname.startsWith(BASE_PATH) ? distFile(distDir, url.pathname) : null;
			if (served === null) {
				throw new UnmappedRequestError(request.method(), request.url());
			}

			await route.fulfill({ status: 200, contentType: served.type, body: fs.readFileSync(served.file) });
		} catch (error) {
			if (!(error instanceof UnmappedRequestError)) {
				throw error;
			}

			unmapped.push(error.message);
			await route.fulfill({ status: 501, contentType: "text/plain", body: error.message });
		}
	});

	return unmapped;
}
