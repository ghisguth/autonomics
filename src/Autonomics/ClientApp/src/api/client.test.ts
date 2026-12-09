import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiError, fetchStatus, fetchSyncRuns, getJson, uploadFitIndexCsv } from "./client";
import type { FitIndexUploadResponse } from "./types";

function problem(status: number, body: Record<string, unknown>): Response {
	return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/problem+json" } });
}

describe("api client", () => {
	afterEach(() => vi.restoreAllMocks());

	it("builds the query and leaves out undefined values", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("[]"));

		await getJson("summary", { from: "2026-01-01", to: "2026-02-01", skip: undefined, limit: 5 });

		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/summary?from=2026-01-01&to=2026-02-01&limit=5");
	});

	it("adds no question mark without a query", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("{}"));

		await getJson("status");
		await getJson("status", {});

		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual(["/autonomics/api/status", "/autonomics/api/status"]);
	});

	it("keeps fetchStatus on exactly /autonomics/api/status", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("{}"));

		await fetchStatus();

		expect(fetchMock).toHaveBeenCalledWith("/autonomics/api/status", expect.anything());
	});

	it("asks for the newest sync runs with a limit", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("[]"));

		await fetchSyncRuns(1);

		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/sync/runs?limit=1");
	});

	it("turns a 503 problem into an ApiError with its title", async () => {
		vi.spyOn(globalThis, "fetch").mockResolvedValue(problem(503, { title: "No database is configured.", status: 503 }));

		const error = await getJson("sync/runs").catch((e: unknown) => e);

		expect(error).toBeInstanceOf(ApiError);
		expect(error).toMatchObject({ status: 503, title: "No database is configured.", detail: null, errors: null });
		expect((error as ApiError).message).toBe("No database is configured.");
	});

	it("keeps the problem detail and field errors", async () => {
		vi.spyOn(globalThis, "fetch").mockResolvedValue(problem(400, { title: "Invalid CSV", detail: "Line 3: bad date", errors: { baselineDays: ["too small"] } }));

		const error = (await getJson("settings").catch((e: unknown) => e)) as ApiError;

		expect(error).toMatchObject({ status: 400, title: "Invalid CSV", detail: "Line 3: bad date", errors: { baselineDays: ["too small"] } });
	});

	it("names the HTTP status when the body is not a problem", async () => {
		vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("", { status: 502 }));

		const error = (await getJson("status").catch((e: unknown) => e)) as ApiError;

		expect(error).toMatchObject({ status: 502, title: null, detail: null });
		expect(error.message).toBe("HTTP 502");
	});

	it("posts the CSV as multipart field file", async () => {
		const answer: FitIndexUploadResponse = { uploadId: 1, kind: "scale", filename: "x.csv", sha256: "abc", alreadyStored: false, readings: 2, bodyMeasurementRows: 2 };
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(JSON.stringify(answer)));
		const file = new File(["a,b"], "scale.csv", { type: "text/csv" });

		const result = await uploadFitIndexCsv(file);

		const [url, init] = fetchMock.mock.calls[0];
		expect(url).toBe("/autonomics/api/fitindex/uploads");
		expect(init?.method).toBe("POST");
		expect((init?.body as FormData).get("file")).toBe(file);
		expect(result).toEqual(answer);
	});
});
