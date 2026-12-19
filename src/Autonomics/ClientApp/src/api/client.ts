import { API_GET_TIMEOUT_MS, reportServerReachable, reportServerUnreachable } from "../offline/useOnlineStatus";
import type {
	ActivityDetailDto,
	BodyGoalDto,
	BodyLastDto,
	BodyMeasurementDto,
	DayTag,
	DayTagsDto,
	FitIndexKind,
	FitIndexUploadResponse,
	GarminAuthStatusResponse,
	GarminLoginResponse,
	HrZoneProfileDto,
	HypothesesResponse,
	NewHrZoneProfile,
	ReprocessResponse,
	RunComparisonsResponse,
	SettingsDto,
	StatusResponse,
	StrengthResponse,
	SummaryResponse,
	SyncRunDto,
	ThrottleDayDto,
	WeeklyResponse,
	WellnessResponse,
	WorkoutType,
} from "./types";

/** Builds an API URL under the app's base path (`/autonomics/`); never hard-code `/api`. */
export function apiUrl(path: string): string {
	return `${import.meta.env.BASE_URL}api/${path.replace(/^\/+/, "")}`;
}

/** Query values; `undefined` entries are left out. */
export type ApiQuery = Record<string, string | number | undefined>;

/** An API answer that was not 2xx. Carries the RFC 7807 problem fields the server sent, when it sent any. */
export class ApiError extends Error {
	readonly status: number;
	readonly title: string | null;
	readonly detail: string | null;
	readonly errors: Record<string, string[]> | null;
	/** The problem `type` (a URN such as `urn:autonomics:problem:garmin-mfa-rejected`), or `null` when the server sent none. */
	readonly type: string | null;

	constructor(status: number, title: string | null, detail: string | null, errors: Record<string, string[]> | null, type: string | null = null) {
		super(detail ?? title ?? `HTTP ${status}`);
		this.name = "ApiError";
		this.status = status;
		this.title = title;
		this.detail = detail;
		this.errors = errors;
		this.type = type;
	}
}

/** What went wrong, for a message: the problem title, else `HTTP <status>`, else the error's own message. */
export function describeError(error: unknown): string {
	if (error instanceof ApiError) {
		return error.title ?? `HTTP ${error.status}`;
	}

	return error instanceof Error ? error.message : String(error);
}

/** The problem `type` a settings or zone-profile write answers when the reprocess after the stored write failed; the write itself stays stored. */
export const REPROCESS_INTEGRITY_PROBLEM = "urn:autonomics:problem:reprocess-integrity";

function withQuery(path: string, query?: ApiQuery): string {
	const params = new URLSearchParams();
	for (const [key, value] of Object.entries(query ?? {})) {
		if (value !== undefined) {
			params.set(key, String(value));
		}
	}

	const text = params.toString();
	return text === "" ? apiUrl(path) : `${apiUrl(path)}?${text}`;
}

async function toApiError(response: Response): Promise<ApiError> {
	let problem: { title?: unknown; detail?: unknown; errors?: unknown; type?: unknown } = {};
	try {
		const body: unknown = await response.json();
		if (typeof body === "object" && body !== null) {
			problem = body;
		}
	} catch {
		// Not a JSON problem document: the status alone describes it.
	}

	const text = (value: unknown) => (typeof value === "string" && value !== "" ? value : null);
	const errors = typeof problem.errors === "object" && problem.errors !== null ? (problem.errors as Record<string, string[]>) : null;
	return new ApiError(response.status, text(problem.title), text(problem.detail), errors, text(problem.type));
}

async function readJson<T>(response: Response): Promise<T> {
	if (!response.ok) {
		throw await toApiError(response);
	}

	return (await response.json()) as T;
}

function isNetworkError(error: unknown): boolean {
	return error instanceof TypeError || (error instanceof Error && error.name === "TimeoutError");
}

async function fetchGet(url: string, callerSignal?: AbortSignal): Promise<Response> {
	if (callerSignal?.aborted) {
		throw callerSignal.reason ?? new DOMException("The operation was aborted.", "AbortError");
	}

	const controller = new AbortController();
	let timedOut = false;
	let timer: ReturnType<typeof setTimeout> | undefined;
	let onCallerAbort = () => {};

	const timeoutError = new DOMException("The operation timed out.", "TimeoutError");
	const cancelPromise = new Promise<never>((_, reject) => {
		onCallerAbort = () => {
			clearTimeout(timer);
			const reason: unknown = callerSignal?.reason ?? new DOMException("The operation was aborted.", "AbortError");
			controller.abort(reason);
			reject(reason instanceof Error ? reason : new DOMException("The operation was aborted.", "AbortError"));
		};
		callerSignal?.addEventListener("abort", onCallerAbort, { once: true });
		timer = setTimeout(() => {
			timedOut = true;
			controller.abort(timeoutError);
			reject(timeoutError);
		}, API_GET_TIMEOUT_MS);
	});

	try {
		const fetchPromise = fetch(url, { signal: controller.signal });
		// Prevent unhandled rejection if the timeout or caller abort wins the race and fetch rejects later.
		fetchPromise.catch(() => {});
		const response = await Promise.race([fetchPromise, cancelPromise]);
		if (response.ok) {
			reportServerReachable();
		}

		return response;
	} catch (error) {
		if (timedOut || (!callerSignal?.aborted && isNetworkError(error))) {
			reportServerUnreachable();
		}

		throw error;
	} finally {
		clearTimeout(timer);
		callerSignal?.removeEventListener("abort", onCallerAbort);
	}
}

/** `GET /api/<path>` with an optional query, as typed JSON. Non-2xx answers throw an {@link ApiError}. */
export async function getJson<T>(path: string, query?: ApiQuery, signal?: AbortSignal): Promise<T> {
	return readJson<T>(await fetchGet(withQuery(path, query), signal));
}

/** `PUT /api/<path>` with a JSON body, as typed JSON. Non-2xx answers throw an {@link ApiError}. */
export async function putJson<T>(path: string, body: unknown, signal?: AbortSignal): Promise<T> {
	return readJson<T>(await fetch(apiUrl(path), { method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body), signal }));
}

/** `POST /api/<path>` with a JSON body, as typed JSON (a `201` body included). Non-2xx answers throw an {@link ApiError}. */
export async function postJson<T>(path: string, body: unknown, signal?: AbortSignal): Promise<T> {
	return readJson<T>(await fetch(apiUrl(path), { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body), signal }));
}

/** Fetches `GET /api/status`. */
export function fetchStatus(signal?: AbortSignal): Promise<StatusResponse> {
	return getJson<StatusResponse>("status", undefined, signal);
}

/** Fetches `GET /api/sync/runs?limit=`, newest first. */
export function fetchSyncRuns(limit: number, signal?: AbortSignal): Promise<SyncRunDto[]> {
	return getJson<SyncRunDto[]>("sync/runs", { limit }, signal);
}

/** What `POST /api/sync/garmin` started: the run, and whether it was already running (`409`, which answers with that run, not a problem). */
export interface StartSyncResult {
	run: SyncRunDto;
	alreadyRunning: boolean;
}

/** `POST /api/sync/garmin` ("Sync now"): `202` with the running or the skipped run, `409` with the run that is already running; anything else throws an {@link ApiError}. */
export async function startSync(signal?: AbortSignal): Promise<StartSyncResult> {
	const response = await fetch(apiUrl("sync/garmin"), { method: "POST", headers: { "Content-Type": "application/json" }, signal });
	if (response.status === 409) {
		return { run: (await response.json()) as SyncRunDto, alreadyRunning: true };
	}

	return { run: await readJson<SyncRunDto>(response), alreadyRunning: false };
}

/** Fetches `GET /api/auth/garmin/status`: the stored Garmin connection state (Garmin is not contacted). */
export function fetchGarminAuthStatus(signal?: AbortSignal): Promise<GarminAuthStatusResponse> {
	return getJson<GarminAuthStatusResponse>("auth/garmin/status", undefined, signal);
}

/** `POST /api/auth/garmin/login`: logs in with the password once; the password is not kept anywhere here. Failures carry a problem `type`. */
export function loginGarmin(password: string, signal?: AbortSignal): Promise<GarminLoginResponse> {
	return postJson<GarminLoginResponse>("auth/garmin/login", { password }, signal);
}

/** `POST /api/auth/garmin/mfa`: answers the MFA challenge once; a failed attempt ends the challenge. */
export function verifyGarminMfa(challengeId: string, code: string, signal?: AbortSignal): Promise<GarminLoginResponse> {
	return postJson<GarminLoginResponse>("auth/garmin/mfa", { challengeId, code }, signal);
}

/** Uploads a FitIndex CSV as multipart field `file` to `POST /api/fitindex/uploads`. */
export async function uploadFitIndexCsv(file: File): Promise<FitIndexUploadResponse> {
	const body = new FormData();
	body.append("file", file);
	return readJson<FitIndexUploadResponse>(await fetch(apiUrl("fitindex/uploads"), { method: "POST", body }));
}

/** Fetches `GET /api/throttle`: today's Readiness Throttle (the server's Pacific today). */
export function fetchThrottle(signal?: AbortSignal): Promise<ThrottleDayDto> {
	return getJson<ThrottleDayDto>("throttle", undefined, signal);
}

/** Fetches `GET /api/throttle/history?from=&to=`: one day per date, ascending. */
export function fetchThrottleHistory(from: string, to: string, signal?: AbortSignal): Promise<ThrottleDayDto[]> {
	return getJson<ThrottleDayDto[]>("throttle/history", { from, to }, signal);
}

/** Fetches `GET /api/day-tags?from=&to=`: the tagged days of the range, ascending. */
export function fetchDayTags(from: string, to: string, signal?: AbortSignal): Promise<DayTagsDto[]> {
	return getJson<DayTagsDto[]>("day-tags", { from, to }, signal);
}

/** `PUT /api/day-tags/{date}`: replaces the day's tag set; answers with the stored day. */
export function saveDayTags(date: string, tags: readonly DayTag[], signal?: AbortSignal): Promise<DayTagsDto> {
	return putJson<DayTagsDto>(`day-tags/${encodeURIComponent(date)}`, { tags }, signal);
}

/** Fetches `GET /api/settings`: the effective settings. */
export function fetchSettings(signal?: AbortSignal): Promise<SettingsDto> {
	return getJson<SettingsDto>("settings", undefined, signal);
}

/** `PUT /api/settings`: replaces all three sections; answers with the stored settings. */
export function saveSettings(settings: SettingsDto, signal?: AbortSignal): Promise<SettingsDto> {
	return putJson<SettingsDto>("settings", settings, signal);
}

/** Fetches `GET /api/settings/hr-zones`: the append-only zone profile history, newest first. */
export function fetchHrZoneProfiles(signal?: AbortSignal): Promise<HrZoneProfileDto[]> {
	return getJson<HrZoneProfileDto[]>("settings/hr-zones", undefined, signal);
}

/** `POST /api/settings/hr-zones`: appends a profile (`201` with the stored one at any free date; `400` field errors; `409` when a profile already has that `validFrom`). */
export function appendHrZoneProfile(profile: NewHrZoneProfile, signal?: AbortSignal): Promise<HrZoneProfileDto> {
	return postJson<HrZoneProfileDto>("settings/hr-zones", profile, signal);
}

/** `PUT /api/settings/hr-zones/{validFrom}`: replaces the profile of that date in place (`200` with the stored one, its id kept; `404` unknown date; `400` field errors). */
export function replaceHrZoneProfile(validFrom: string, profile: NewHrZoneProfile, signal?: AbortSignal): Promise<HrZoneProfileDto> {
	return putJson<HrZoneProfileDto>(`settings/hr-zones/${encodeURIComponent(validFrom)}`, profile, signal);
}

/** `DELETE /api/settings/hr-zones/{validFrom}`: deletes that profile; the server reprocesses the dates it covered (`204`; `404` unknown date; `500` reprocess-integrity with the delete kept). */
export async function deleteHrZoneProfile(validFrom: string, signal?: AbortSignal): Promise<void> {
	const response = await fetch(apiUrl(`settings/hr-zones/${encodeURIComponent(validFrom)}`), { method: "DELETE", signal });
	if (!response.ok) {
		throw await toApiError(response);
	}
}

/** The inclusive local days of a reprocess; a null end is open. */
export interface ReprocessRange {
	from: string | null;
	to: string | null;
}

/** `POST /api/reprocess` for the activities scope over a range (all dates by default): rebuilds the activity projections from the raw payloads. */
export function reprocessActivities(range: ReprocessRange = { from: null, to: null }, signal?: AbortSignal): Promise<ReprocessResponse> {
	return postJson<ReprocessResponse>("reprocess", { from: range.from, to: range.to, scope: "activities" }, signal);
}

/** Fetches `GET /api/summary?from=&to=`: the executive key numbers of the range. */
export function fetchSummary(from: string, to: string, signal?: AbortSignal): Promise<SummaryResponse> {
	return getJson<SummaryResponse>("summary", { from, to }, signal);
}

/** Fetches `GET /api/weekly?from=&to=`: Monday-to-Sunday rollups, the first and last week clipped to the range. */
export function fetchWeekly(from: string, to: string, signal?: AbortSignal): Promise<WeeklyResponse> {
	return getJson<WeeklyResponse>("weekly", { from, to }, signal);
}

/** Fetches `GET /api/runs/comparisons?from=&to=`: like-for-like runs per workout type, judged by the API. */
export function fetchRunComparisons(from: string, to: string, signal?: AbortSignal): Promise<RunComparisonsResponse> {
	return getJson<RunComparisonsResponse>("runs/comparisons", { from, to }, signal);
}

/** Fetches `GET /api/strength?from=&to=`: strength sessions per routine with the exercise matrix, outliers and deltas judged by the API. */
export function fetchStrength(from: string, to: string, signal?: AbortSignal): Promise<StrengthResponse> {
	return getJson<StrengthResponse>("strength", { from, to }, signal);
}

/** Fetches `GET /api/activities/{activityId}`: the stored stats, the matched rule, the zones against the profile in force and, for strength, the working sets. */
export function fetchActivityDetail(activityId: number, signal?: AbortSignal): Promise<ActivityDetailDto> {
	return getJson<ActivityDetailDto>(`activities/${activityId}`, undefined, signal);
}

/** `PUT /api/activities/{activityId}/workout-type`: sets the run's manual workout type, or clears it with `null`; the server reprocesses the activity's day and answers with the refreshed detail. */
export function saveWorkoutTypeOverride(activityId: number, workoutType: WorkoutType | null, signal?: AbortSignal): Promise<ActivityDetailDto> {
	return putJson<ActivityDetailDto>(`activities/${activityId}/workout-type`, { workoutType }, signal);
}

/** Fetches `GET /api/wellness?from=&to=&metrics=`: one row per stored day with only the requested keys filled, plus the VO2 trend when `vo2Max` is requested. */
export function fetchWellness(from: string, to: string, metrics: readonly string[], signal?: AbortSignal): Promise<WellnessResponse> {
	return getJson<WellnessResponse>("wellness", { from, to, metrics: metrics.length === 0 ? undefined : metrics.join(",") }, signal);
}

/** Fetches `GET /api/body?from=&to=`: every scale and tape reading dated in the range, by `measuredLocal`, `kind`, `seq`. */
export function fetchBody(from: string, to: string, signal?: AbortSignal): Promise<BodyMeasurementDto[]> {
	return getJson<BodyMeasurementDto[]>("body", { from, to }, signal);
}

/** Fetches `GET /api/body/last?kind=`: the date of the most recent reading of the kind, `null` when it has no reading at all. */
export function fetchBodyLast(kind: FitIndexKind, signal?: AbortSignal): Promise<BodyLastDto> {
	return getJson<BodyLastDto>("body/last", { kind }, signal);
}

/** Fetches `GET /api/body/goal?date=`: the goal and cut-tracker verdict as of the date. */
export function fetchBodyGoal(date: string, signal?: AbortSignal): Promise<BodyGoalDto> {
	return getJson<BodyGoalDto>("body/goal", { date }, signal);
}

/** Fetches `GET /api/hypotheses`: the 14 weekly hypothesis tests over the whole history, as the API computed them. */
export function fetchHypotheses(signal?: AbortSignal): Promise<HypothesesResponse> {
	return getJson<HypothesesResponse>("hypotheses", undefined, signal);
}

/** The file name the Markdown export of a range is saved as; the server names its download the same way. */
export function exportFileName(from: string, to: string): string {
	return `autonomics-${from}-${to}.md`;
}

/** Fetches `GET /api/export/markdown?from=&to=`: the range as one Markdown report. Non-2xx answers throw an {@link ApiError}. */
export async function fetchMarkdownExport(from: string, to: string, signal?: AbortSignal): Promise<string> {
	const response = await fetchGet(withQuery("export/markdown", { from, to }), signal);
	if (!response.ok) {
		throw await toApiError(response);
	}

	return response.text();
}
