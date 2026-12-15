import fs from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";
import type { ThrottleDayDto, WeeklyResponse, WeeklyRollupDto } from "../../src/api/types";
import wireContract from "../../src/api/wireContract.json";
import { addDays } from "../../src/dateRange/range";
import { metricsOf, wellnessFamilies } from "../../src/wellness/wellnessFamilies";
import { ACTIVITY_DETAIL_PATHS } from "./activity";
import { bodyReadings } from "./body";
import { catalog } from "./catalog";
import { frozenDate } from "./clock";
import { answerApi, API_PREFIX, routes, UnmappedRequestError } from "./routes";
import { FAILING_PATHS, SCENARIOS, type Scenario } from "./scenarios";
import { defaultRange, isRed, signal } from "./throttle";
import { wellnessDays } from "./wellness";

/** The Readiness Throttle rule of docs/architecture/ANALYTICS.md written out: HRV, sleep and readiness, "F" fired and "-" not fired, to the condition. Short sleep never votes. */
const RULE: Record<string, "red" | "green"> = {
	"---": "green",
	"--F": "green",
	"-F-": "green",
	"-FF": "red",
	"F--": "red",
	"F-F": "red",
	"FF-": "red",
	FFF: "red",
};

const types: Record<string, Record<string, string>> = wireContract.types;
const enums: Record<string, string[]> = wireContract.enums;

/** The mismatches between `value` and the wire type `spec` (`"number | null"`, `"ThrottleSignalDto[]"`, an enum name, ...). */
function problems(spec: string, value: unknown, path: string): string[] {
	if (spec.endsWith(" | null")) {
		return value === null ? [] : problems(spec.slice(0, -" | null".length), value, path);
	}

	if (spec.endsWith("[]")) {
		return Array.isArray(value) ? value.flatMap((item, index) => problems(spec.slice(0, -2), item, `${path}[${index}]`)) : [`${path}: expected an array`];
	}

	if (spec === "string" || spec === "number" || spec === "boolean") {
		return typeof value === spec ? [] : [`${path}: expected ${spec}, got ${value === null ? "null" : typeof value}`];
	}

	if (spec in enums) {
		return enums[spec].includes(String(value)) ? [] : [`${path}: ${String(value)} is not a ${spec}`];
	}

	const shape = types[spec];
	if (shape === undefined) {
		return [`${path}: unknown wire type ${spec}`];
	}

	if (typeof value !== "object" || value === null) {
		return [`${path}: expected a ${spec}`];
	}

	const actual = Object.keys(value).sort();
	const expected = Object.keys(shape).sort();
	const keyProblems = actual.join() === expected.join() ? [] : [`${path}: keys ${actual.join(",")} differ from ${spec} (${expected.join(",")})`];
	return [...keyProblems, ...Object.entries(shape).flatMap(([key, fieldSpec]) => problems(fieldSpec, (value as Record<string, unknown>)[key], `${path}.${key}`))];
}

const api = (pathAndQuery: string) => new URL(`http://autonomics.visual${API_PREFIX}${pathAndQuery}`);
const rangeQuery = `from=${defaultRange.from}&to=${defaultRange.to}`;
const ask = (pathAndQuery: string, scenario: Scenario = "normal") => answerApi("GET", api(pathAndQuery), scenario);

/** The GET paths `src/api/client.ts` reads (`getJson<T>("path"`), the endpoints every page can send. */
function clientGetPaths(): string[] {
	const source = fs.readFileSync(path.join(__dirname, "../../src/api/client.ts"), "utf8");
	return [...new Set([...source.matchAll(/getJson<[^>]*>\(\s*"([^"]+)"/g)].map((match) => match[1]))].sort();
}

describe("visual fixtures", () => {
	it("has a generator for every endpoint the client reads", () => {
		expect(clientGetPaths()).toHaveLength(17);
		expect([...new Set(routes.map((route) => route.path))].sort()).toEqual([...clientGetPaths(), ...ACTIVITY_DETAIL_PATHS].sort());
	});

	it("covers every DTO the endpoints answer with", () => {
		expect(new Set(catalog.map((entry) => entry.dto))).toEqual(
			new Set([
				"StatusResponse",
				"GarminAuthStatusResponse",
				"SyncRunDto[]",
				"SettingsDto",
				"HrZoneProfileDto[]",
				"ThrottleDayDto",
				"ThrottleDayDto[]",
				"DayTagsDto[]",
				"SummaryResponse",
				"WeeklyResponse",
				"RunComparisonsResponse",
				"StrengthResponse",
				"ActivityDetailDto",
				"WellnessResponse",
				"BodyMeasurementDto[]",
				"BodyGoalDto",
				"BodyLastDto",
				"HypothesesResponse",
			]),
		);
	});

	it("matches wireContract.json key for key and type for type, in every scenario", () => {
		const found = catalog.flatMap((entry, index) => problems(entry.dto, entry.value, `${entry.label}#${index}`));
		expect(found).toEqual([]);
	});

	it("covers the 90 default days with one throttle day each", () => {
		expect(ask(`throttle/history?${rangeQuery}`).body as unknown[]).toHaveLength(90);
	});

	it("has a wellness route per family whose rows hold only the family's metrics", () => {
		for (const family of wellnessFamilies) {
			const metrics = metricsOf(family);
			const answer = ask(`wellness?${rangeQuery}&metrics=${encodeURIComponent(metrics.join(","))}`).body as { days: Record<string, unknown>[]; vo2Trend: unknown };
			expect(answer.days.length).toBeGreaterThan(80);
			const filled = new Set(
				answer.days.flatMap((day) =>
					Object.entries(day)
						.filter(([, value]) => value !== null)
						.map(([key]) => key),
				),
			);
			expect([...filled].filter((key) => key !== "date" && !metrics.some((metric) => metric === key))).toEqual([]);
			expect(answer.vo2Trend !== null).toBe(metrics.some((metric) => metric === "vo2Max"));
		}
	});

	it("keeps the values where production's are", () => {
		const within = (values: (number | null)[], low: number, high: number) => values.filter((value): value is number => value !== null).every((value) => value >= low && value <= high);
		expect(
			within(
				wellnessDays.map((day) => day.hrvLastNightMs),
				40,
				70,
			),
		).toBe(true);
		expect(
			within(
				wellnessDays.map((day) => day.restingHrBpm),
				44,
				55,
			),
		).toBe(true);
		expect(
			within(
				wellnessDays.map((day) => day.vo2Max),
				49,
				53,
			),
		).toBe(true);
	});

	it("builds the weekly SUM fields as sums, not means", () => {
		// The wire contract sums steps, activeKcal, vigorousMinutes and sleepS per week (WeeklyRollups.cs Rounding.Sum),
		// so the lock compares each week against the summed wellness days the way the server computes them.
		const { weeks } = ask(`weekly?${rangeQuery}`).body as { weeks: WeeklyRollupDto[] };
		expect(weeks.length).toBeGreaterThan(0);
		for (const week of weeks) {
			const days = wellnessDays.filter((day) => day.date >= week.from && day.date <= week.to);
			expect(days.length, week.from).toBeGreaterThan(0);
			const total = (pick: (day: (typeof wellnessDays)[number]) => number | null) => days.reduce((accumulator, day) => accumulator + (pick(day) ?? 0), 0);
			expect(week.wellness.steps, `${week.from} steps`).toBe(total((day) => day.steps));
			expect(week.wellness.activeKcal, `${week.from} activeKcal`).toBe(total((day) => day.activeKcal));
			expect(week.wellness.vigorousMinutes, `${week.from} vigorousMinutes`).toBe(total((day) => day.vigorousMinutes));
			expect(week.wellness.sleepS, `${week.from} sleepS`).toBe(total((day) => day.sleepS));
		}
	});

	it("serves a weekly digest for the last full week, none in the empty scenario", () => {
		// Wire type: the fixture answers WeeklyResponse; the wire-shape test above locks its keys.
		const normal = ask(`weekly?${rangeQuery}`).body as WeeklyResponse;
		expect(normal.digestWeekStart).toBe("2026-11-09");
		expect(normal.digest.map((entry) => entry.topic)).toEqual(["hrv", "restingHr", "longRun", "weight"]);
		expect((ask(`weekly?${rangeQuery}`, "empty").body as WeeklyResponse).digest).toEqual([]);
	});

	it("leaves a weigh-in gap of five weeks and has gap days in the wellness rows", () => {
		const weighIns = [...new Set(bodyReadings.filter((reading) => reading.kind === "scale").map((reading) => reading.date))];
		const longest = Math.max(...weighIns.slice(1).map((date, index) => (Date.parse(date) - Date.parse(weighIns[index])) / 86_400_000));
		expect(longest).toBeGreaterThanOrEqual(35);
		expect(wellnessDays.length).toBeLessThan(90);
		expect(addDays(defaultRange.from, 89)).toBe(defaultRange.to);
	});
});

describe("scenarios", () => {
	const dashboard = (scenario: Scenario) => ({ today: ask("throttle", scenario), history: ask(`throttle/history?${rangeQuery}`, scenario) });

	it("differ: red-day turns today red, normal does not", () => {
		const normal = dashboard("normal");
		const red = dashboard("red-day");
		expect((normal.today.body as { condition: string }).condition).toBe("green");
		expect((red.today.body as { condition: string }).condition).toBe("red");
		expect(JSON.stringify(red)).not.toEqual(JSON.stringify(normal));
		expect((red.history.body as { condition: string }[]).at(-1)?.condition).toBe("red");
	});

	it("serves only throttle days whose condition follows the product rule", () => {
		for (const scenario of SCENARIOS) {
			const answers = [ask("throttle", scenario), ask(`throttle/history?${rangeQuery}`, scenario)].filter((answer) => answer.status === 200);
			const days = answers.flatMap((answer) => (Array.isArray(answer.body) ? answer.body : [answer.body])) as ThrottleDayDto[];
			for (const day of days.filter((candidate) => candidate.condition !== "unknown")) {
				expect(day.condition, `${scenario} ${day.date}`).toBe(RULE[[day.hrv, day.sleep, day.readiness].map((signal) => (signal.verdict === "fired" ? "F" : "-")).join("")]);
			}
		}
	});

	it("isRed follows the product rule for all eight HRV, sleep and readiness combinations", () => {
		for (const [combination, condition] of Object.entries(RULE)) {
			const [hrv, sleep, readiness] = [...combination].map((vote) => signal(vote === "F" ? "fired" : "clear", 50, 50, 45, null));
			expect(isRed(hrv, sleep, readiness) ? "red" : "green", combination).toBe(condition);
		}
	});

	it("garmin-expired answers an expired session", () => {
		expect((ask("auth/garmin/status", "garmin-expired").body as { status: string }).status).toBe("expired");
		expect((ask("auth/garmin/status").body as { status: string }).status).toBe("connected");
	});

	it("sync-failed answers a blocked run with failed endpoints and a running pause, normal a clean one", () => {
		const [failed] = ask("sync/runs?limit=1", "sync-failed").body as { status: string; failedEndpoints: unknown[]; failedSteps: unknown[]; coolDownUntil: string }[];
		expect(failed.status).toBe("failed");
		expect(failed.failedEndpoints).toHaveLength(3);
		expect(failed.failedSteps).toHaveLength(3);
		expect(new Date(failed.coolDownUntil).getTime()).toBeGreaterThan(frozenDate.getTime());
		expect((ask("sync/runs?limit=1").body as { status: string }[])[0].status).toBe("succeeded");
		expect(ask("sync/runs?limit=5", "sync-failed").body).toEqual(ask("sync/runs?limit=1", "sync-failed").body);
		expect(ask("sync/runs?limit=5").body).toEqual(ask("sync/runs?limit=1").body);
	});

	it("empty answers every range endpoint with its empty shape", () => {
		expect(ask(`summary?${rangeQuery}`, "empty").body).toMatchObject({ daysWithData: 0, runSessions: 0 });
		expect((ask(`weekly?${rangeQuery}`, "empty").body as { weeks: { daysWithData: number }[] }).weeks.every((week) => week.daysWithData === 0)).toBe(true);
		expect(ask(`runs/comparisons?${rangeQuery}`, "empty").body).toMatchObject({ totalRuns: 0, groups: [] });
		expect(ask(`strength?${rangeQuery}`, "empty").body).toMatchObject({ sessions: 0, routines: [] });
		expect(ask(`body?${rangeQuery}`, "empty").body).toEqual([]);
		expect(ask(`throttle/history?${rangeQuery}`, "empty").body).toEqual([]);
		expect(ask(`day-tags?${rangeQuery}`, "empty").body).toEqual([]);
		for (const family of wellnessFamilies) {
			expect(ask(`wellness?${rangeQuery}&metrics=${encodeURIComponent(metricsOf(family).join(","))}`, "empty").body).toMatchObject({ days: [], vo2Trend: null });
		}
	});

	it("api-error answers a 500 problem detail on the failing endpoints only", () => {
		for (const route of routes) {
			const query = new URLSearchParams(Object.entries(route.query).map(([key, value]) => [key, String(value)]));
			const answer = ask(`${route.path}?${query}`, "api-error");
			expect(answer.status).toBe(FAILING_PATHS.has(route.path) ? 500 : 200);
		}

		expect(ask("throttle", "api-error").body).toMatchObject({ status: 500, title: "Internal Server Error" });
	});

	it("are listed once each", () => {
		expect(new Set(SCENARIOS).size).toBe(SCENARIOS.length);
	});
});

describe("committed baselines", () => {
	const baselines = path.join(__dirname, "../baselines");
	const read = (file: string) => (fs.existsSync(path.join(baselines, file)) ? fs.readFileSync(path.join(baselines, file)) : null);

	it("show the red day and the normal day differently on the dashboard", () => {
		for (const project of ["desktop-light", "desktop-dark", "mobile-light", "mobile-dark"]) {
			const normal = read(`pages.spec.ts/dashboard-${project}.png`);
			const red = read(`scenarios.spec.ts/red-day-dashboard-${project}.png`);
			expect(normal, `normal dashboard ${project}`).not.toBeNull();
			expect(red, `red-day dashboard ${project}`).not.toBeNull();
			expect(red?.equals(normal as Buffer)).toBe(false);
		}
	});
});

describe("answerApi", () => {
	const unknown = (method: string, url: string) => () => answerApi(method, new URL(url));

	it("refuses an unknown path and names the URL", () => {
		const url = "http://autonomics.visual/autonomics/api/not-a-route";
		expect(unknown("GET", url)).toThrow(UnmappedRequestError);
		expect(unknown("GET", url)).toThrow(url);
	});

	it("refuses a known path with another query", () => {
		expect(unknown("GET", "http://autonomics.visual/autonomics/api/throttle/history?from=2020-01-01&to=2020-01-02")).toThrow("throttle/history?from=2020-01-01");
		expect(unknown("GET", "http://autonomics.visual/autonomics/api/sync/runs?limit=2")).toThrow(UnmappedRequestError);
	});

	it("refuses another method and a path outside the API", () => {
		expect(unknown("POST", "http://autonomics.visual/autonomics/api/status")).toThrow(UnmappedRequestError);
		expect(unknown("GET", "http://autonomics.visual/elsewhere/status")).toThrow("/elsewhere/status");
	});

	it("answers a mapped request", () => {
		expect(answerApi("GET", new URL("http://autonomics.visual/autonomics/api/status")).status).toBe(200);
	});
});
