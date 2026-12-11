import { describe, expect, it } from "vitest";
import wireContract from "../../src/api/wireContract.json";
import { answerApi, UnmappedRequestError } from "./routes";
import { catalog } from "./catalog";
import { defaultRange } from "./throttle";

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

describe("visual fixtures", () => {
	it("has fixtures for the dashboard", () => {
		expect(new Set(catalog.map((entry) => entry.dto))).toEqual(new Set(["StatusResponse", "GarminAuthStatusResponse", "SyncRunDto", "SettingsDto", "ThrottleDayDto"]));
	});

	it("matches wireContract.json key for key and type for type", () => {
		const found = catalog.flatMap((entry, index) => problems(entry.dto, entry.value, `${entry.dto}#${index}`));
		expect(found).toEqual([]);
	});

	it("covers the 90 default days with one throttle day each", () => {
		const days = answerApi("GET", new URL(`http://autonomics.visual/autonomics/api/throttle/history?from=${defaultRange.from}&to=${defaultRange.to}`)).body as unknown[];
		expect(days).toHaveLength(90);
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
		expect(unknown("GET", "http://autonomics.visual/autonomics/api/sync/runs?limit=5")).toThrow(UnmappedRequestError);
	});

	it("refuses another method and a path outside the API", () => {
		expect(unknown("POST", "http://autonomics.visual/autonomics/api/status")).toThrow(UnmappedRequestError);
		expect(unknown("GET", "http://autonomics.visual/elsewhere/status")).toThrow("/elsewhere/status");
	});

	it("answers a mapped request", () => {
		expect(answerApi("GET", new URL("http://autonomics.visual/autonomics/api/status")).status).toBe(200);
	});
});
