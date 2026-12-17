import { afterEach, describe, expect, it, vi } from "vitest";
import {
	ApiError,
	describeError,
	fetchActivityDetail,
	fetchGarminAuthStatus,
	fetchHypotheses,
	loginGarmin,
	startSync,
	verifyGarminMfa,
	fetchSettings,
	fetchRunComparisons,
	fetchStatus,
	fetchStrength,
	fetchSummary,
	fetchBody,
	fetchBodyGoal,
	fetchBodyLast,
	fetchSyncRuns,
	fetchWellness,
	fetchThrottle,
	fetchThrottleHistory,
	fetchWeekly,
	fetchDayTags,
	saveDayTags,
	saveWorkoutTypeOverride,
	getJson,
	postJson,
	putJson,
	appendHrZoneProfile,
	deleteHrZoneProfile,
	fetchHrZoneProfiles,
	replaceHrZoneProfile,
	REPROCESS_INTEGRITY_PROBLEM,
	reprocessActivities,
	saveSettings,
	uploadFitIndexCsv,
} from "./client";
import type { FitIndexUploadResponse, SettingsDto, SyncRunDto } from "./types";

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

	it("keeps fetchActivityDetail on exactly /autonomics/api/activities/90000000011", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("{}"));

		await fetchActivityDetail(90000000011);

		expect(fetchMock).toHaveBeenCalledWith("/autonomics/api/activities/90000000011", expect.anything());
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

	it("puts JSON to the settings route", async () => {
		const settings = { throttle: { minimumSignals: 2 } } as SettingsDto;
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(JSON.stringify(settings)));

		const result = await saveSettings(settings);

		const [url, init] = fetchMock.mock.calls[0];
		expect(url).toBe("/autonomics/api/settings");
		expect(init?.method).toBe("PUT");
		expect(new Headers(init?.headers).get("Content-Type")).toBe("application/json");
		expect(JSON.parse(init?.body as string)).toEqual(settings);
		expect(result).toEqual(settings);
	});

	it("turns a 400 on a PUT into an ApiError with its field errors", async () => {
		vi.spyOn(globalThis, "fetch").mockResolvedValue(problem(400, { title: "One or more validation errors occurred.", errors: { "$.throttle.baselineDays": ["not an integer"] } }));

		const error = (await putJson("settings", {}).catch((e: unknown) => e)) as ApiError;

		expect(error).toBeInstanceOf(ApiError);
		expect(error).toMatchObject({ status: 400, errors: { "$.throttle.baselineDays": ["not an integer"] } });
	});

	it("reads the throttle without a query and its history with the range", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("[]"));

		await fetchThrottle();
		await fetchThrottleHistory("2026-11-10", "2026-12-09");
		await fetchSettings();

		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual(["/autonomics/api/throttle", "/autonomics/api/throttle/history?from=2026-11-10&to=2026-12-09", "/autonomics/api/settings"]);
	});

	it("reads the day tags of a range and puts a day's full set", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("[]"));

		await fetchDayTags("2026-11-10", "2026-12-09");
		await saveDayTags("2026-11-20", ["illness", "fast"]);

		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/day-tags?from=2026-11-10&to=2026-12-09");
		expect(fetchMock.mock.calls[1][0]).toBe("/autonomics/api/day-tags/2026-11-20");
		expect(fetchMock.mock.calls[1][1]?.method).toBe("PUT");
		expect(JSON.parse(fetchMock.mock.calls[1][1]?.body as string)).toEqual({ tags: ["illness", "fast"] });
	});

	it("saves and clears a run's workout-type override", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("{}"));

		await saveWorkoutTypeOverride(7, "threshold");
		await saveWorkoutTypeOverride(7, null);

		expect(fetchMock.mock.calls.map((call) => String(call[0]))).toEqual(["/autonomics/api/activities/7/workout-type", "/autonomics/api/activities/7/workout-type"]);
		expect(fetchMock.mock.calls[0][1]?.method).toBe("PUT");
		expect(fetchMock.mock.calls[0][1]?.body).toBe('{"workoutType":"threshold"}');
		expect(fetchMock.mock.calls[1][1]?.body).toBe('{"workoutType":null}');
	});

	it("fetches the summary and the weekly rollups for a range", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("{}"));

		await fetchSummary("2026-08-14", "2026-11-18");
		await fetchWeekly("2026-08-14", "2026-11-18");

		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual(["/autonomics/api/summary?from=2026-08-14&to=2026-11-18", "/autonomics/api/weekly?from=2026-08-14&to=2026-11-18"]);
	});

	it("fetches the run comparisons for a range", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("{}"));

		await fetchRunComparisons("2026-08-14", "2026-11-18");

		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual(["/autonomics/api/runs/comparisons?from=2026-08-14&to=2026-11-18"]);
	});

	it("asks for the strength progression of a range", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("{}"));

		await fetchStrength("2026-08-14", "2026-11-18");

		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual(["/autonomics/api/strength?from=2026-08-14&to=2026-11-18"]);
	});

	it("fetches the hypotheses report with no query", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response("{}"));

		await fetchHypotheses();

		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual(["/autonomics/api/hypotheses"]);
	});

	it("describes an error by its problem title, else its HTTP status", () => {
		expect(describeError(new ApiError(503, "No database is configured.", null, null))).toBe("No database is configured.");
		expect(describeError(new ApiError(502, null, null, null))).toBe("HTTP 502");
		expect(describeError(new TypeError("Failed to fetch"))).toBe("Failed to fetch");
	});

	it("requests wellness with the comma-joined metrics, body with the range, the last-reading kind and the goal date", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("[]"));

		await fetchWellness("2026-08-14", "2026-11-18", ["sleepScore", "sleepS"]);
		await fetchWellness("2026-08-14", "2026-11-18", []);
		await fetchBody("2026-08-14", "2026-11-18");
		await fetchBodyLast("scale");
		await fetchBodyGoal("2026-11-18");

		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual([
			"/autonomics/api/wellness?from=2026-08-14&to=2026-11-18&metrics=sleepScore%2CsleepS",
			"/autonomics/api/wellness?from=2026-08-14&to=2026-11-18",
			"/autonomics/api/body?from=2026-08-14&to=2026-11-18",
			"/autonomics/api/body/last?kind=scale",
			"/autonomics/api/body/goal?date=2026-11-18",
		]);
	});

	it("posts JSON and reads a 201 body", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(JSON.stringify({ id: 3 }), { status: 201 }));

		const stored = await postJson<{ id: number }>("settings/hr-zones", { a: 1 });

		expect(stored).toEqual({ id: 3 });
		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/settings/hr-zones");
		expect(fetchMock.mock.calls[0][1]).toMatchObject({ method: "POST", headers: { "Content-Type": "application/json" }, body: '{"a":1}' });
	});

	it("turns a 409 on a POST into an ApiError with the title", async () => {
		vi.spyOn(globalThis, "fetch").mockResolvedValue(problem(409, { title: "validFrom must be after the newest profile's validFrom." }));

		const error = (await postJson("settings/hr-zones", {}).catch((e: unknown) => e)) as ApiError;

		expect(error).toMatchObject({ status: 409, title: "validFrom must be after the newest profile's validFrom." });
	});

	it("reads the zone profiles, appends one and reprocesses the activities of all dates", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("[]"));

		await fetchHrZoneProfiles();
		await appendHrZoneProfile({ validFrom: "2026-01-01", method: "garmin", maxHrBpm: 190, restingHrBpm: 50, z1Floor: 100, z2Floor: 120, z3Floor: 140, z4Floor: 160, z5Floor: 180, note: null });
		await reprocessActivities();

		expect(fetchMock.mock.calls.map((call) => [call[0], call[1]?.method])).toEqual([
			["/autonomics/api/settings/hr-zones", undefined],
			["/autonomics/api/settings/hr-zones", "POST"],
			["/autonomics/api/reprocess", "POST"],
		]);
		expect(fetchMock.mock.calls[2][1]?.body).toBe('{"from":null,"to":null,"scope":"activities"}');
	});

	it("replaces a zone profile by its encoded date with PUT", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("{}"));
		const body = { validFrom: "2026-01-01", method: "garmin" as const, maxHrBpm: 190, restingHrBpm: 50, z1Floor: 100, z2Floor: 120, z3Floor: 140, z4Floor: 160, z5Floor: 180, note: null };

		await replaceHrZoneProfile("2026-01-01", body);

		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/settings/hr-zones/2026-01-01");
		expect(fetchMock.mock.calls[0][1]).toMatchObject({ method: "PUT", body: JSON.stringify(body) });
		await replaceHrZoneProfile("a/b c", body);
		expect(fetchMock.mock.calls[1][0]).toBe("/autonomics/api/settings/hr-zones/a%2Fb%20c");
	});

	it("deletes a zone profile by its encoded date and resolves on 204", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(null, { status: 204 }));

		const result = await deleteHrZoneProfile("2026-01-01");

		expect(result).toBeUndefined();
		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/settings/hr-zones/2026-01-01");
		expect(fetchMock.mock.calls[0][1]).toMatchObject({ method: "DELETE" });
		await deleteHrZoneProfile("a/b c");
		expect(fetchMock.mock.calls[1][0]).toBe("/autonomics/api/settings/hr-zones/a%2Fb%20c");
		expect(fetchMock.mock.calls[1][1]).toMatchObject({ method: "DELETE" });
	});

	it("turns a 500 integrity problem on a DELETE into an ApiError", async () => {
		vi.spyOn(globalThis, "fetch").mockResolvedValue(problem(500, { type: REPROCESS_INTEGRITY_PROBLEM, title: "Profile deleted; the reprocess failed.", detail: "Activity 90000000010 cannot be used." }));

		const error = (await deleteHrZoneProfile("2026-06-01").catch((e: unknown) => e)) as ApiError;

		expect(error).toBeInstanceOf(ApiError);
		expect(error).toMatchObject({ status: 500, type: REPROCESS_INTEGRITY_PROBLEM, title: "Profile deleted; the reprocess failed.", detail: "Activity 90000000010 cannot be used." });
	});

	it("reprocesses the activities of a date range", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("{}"));

		await reprocessActivities({ from: "2026-06-01", to: "2026-12-31" });
		await reprocessActivities({ from: "2026-06-01", to: null });

		expect(fetchMock.mock.calls[0][1]?.body).toBe('{"from":"2026-06-01","to":"2026-12-31","scope":"activities"}');
		expect(fetchMock.mock.calls[1][1]?.body).toBe('{"from":"2026-06-01","to":null,"scope":"activities"}');
	});

	it("keeps the problem type on an ApiError, and null when the server sent none", async () => {
		const typed = problem(422, { type: "urn:autonomics:problem:garmin-mfa-rejected", title: "Garmin rejected the MFA code." });
		const plain = problem(500, { title: "Boom" });
		vi.spyOn(globalThis, "fetch").mockResolvedValueOnce(typed).mockResolvedValueOnce(plain);

		const first = (await getJson("x").catch((e: unknown) => e)) as ApiError;
		const second = (await getJson("x").catch((e: unknown) => e)) as ApiError;

		expect(first.type).toBe("urn:autonomics:problem:garmin-mfa-rejected");
		expect(second.type).toBeNull();
		expect(new ApiError(503, "t", null, null).type).toBeNull();
	});

	it("reads the Garmin connection state from the auth route", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(JSON.stringify({ status: "expired", updatedAt: null, lastError: null })));

		const state = await fetchGarminAuthStatus();

		expect(state.status).toBe("expired");
		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/auth/garmin/status");
	});

	it("posts the password and the MFA code to the auth routes under the base path", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({ status: "mfaPending", challengeId: "c1", challengeExpiresAt: "2026-12-10T08:05:00Z" })));

		const login = await loginGarmin("mock-password");
		await verifyGarminMfa("c1", "123456");

		expect(login.challengeId).toBe("c1");
		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual(["/autonomics/api/auth/garmin/login", "/autonomics/api/auth/garmin/mfa"]);
		expect(fetchMock.mock.calls[0][1]).toMatchObject({ method: "POST", body: '{"password":"mock-password"}' });
		expect(fetchMock.mock.calls[1][1]).toMatchObject({ method: "POST", body: '{"challengeId":"c1","code":"123456"}' });
	});

	describe("startSync", () => {
		const running: SyncRunDto = {
			id: 9,
			trigger: "manual",
			status: "running",
			startedAt: "2026-12-10T08:00:00Z",
			finishedAt: null,
			dailyUpserts: 0,
			activitiesAdded: 0,
			error: null,
			windowFrom: null,
			windowTo: null,
			resumeFrom: null,
			failures: 0,
			failedEndpoints: [],
			failedSteps: [],
			coolDownUntil: null,
		};

		it("returns the run of a 202", async () => {
			const fetchMock = vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(JSON.stringify(running), { status: 202 }));

			const result = await startSync();

			expect(result).toEqual({ run: running, alreadyRunning: false });
			expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/sync/garmin");
			expect(fetchMock.mock.calls[0][1]).toMatchObject({ method: "POST", headers: { "Content-Type": "application/json" } });
		});

		it("returns the running run of a 409 as alreadyRunning, not as an error", async () => {
			vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(JSON.stringify({ ...running, trigger: "schedule" }), { status: 409 }));

			const result = await startSync();

			expect(result.alreadyRunning).toBe(true);
			expect(result.run.trigger).toBe("schedule");
		});

		it("throws an ApiError for any other failure", async () => {
			vi.spyOn(globalThis, "fetch").mockResolvedValue(problem(503, { title: "No database is configured." }));

			const error = (await startSync().catch((e: unknown) => e)) as ApiError;

			expect(error).toBeInstanceOf(ApiError);
			expect(error.status).toBe(503);
		});
	});
});
