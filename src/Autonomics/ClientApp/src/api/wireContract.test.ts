import { describe, expect, it } from "vitest";

import { DEPENDENCY_STATUSES, SYNC_RUN_STATUSES, SYNC_TRIGGERS, type DependencyStatus, type StatusResponse, type SyncRunDto, type SyncRunStatus, type SyncTrigger } from "./types";
import wireContract from "./wireContract.json";

// The wire type string of a TypeScript field; a field whose type is not listed here cannot be described and fails tsc.
type BaseWireType<T> = [T] extends [DependencyStatus]
	? "DependencyStatus"
	: [T] extends [SyncRunStatus]
		? "SyncRunStatus"
		: [T] extends [SyncTrigger]
			? "SyncTrigger"
			: [T] extends [string]
				? "string"
				: [T] extends [number]
					? "number"
					: [T] extends [boolean]
						? "boolean"
						: never;

type WireType<T> = null extends T ? `${BaseWireType<Exclude<T, null>>} | null` : BaseWireType<T>;

type Descriptor<T> = { [K in keyof T]-?: WireType<T[K]> };

const TS_ENUMS: Record<keyof typeof wireContract.enums, readonly string[]> = {
	DependencyStatus: DEPENDENCY_STATUSES,
	SyncRunStatus: SYNC_RUN_STATUSES,
	SyncTrigger: SYNC_TRIGGERS,
};

const statusResponse: Descriptor<StatusResponse> = {
	application: "string",
	version: "string",
	environment: "string",
	serverTimeUtc: "string",
	database: "DependencyStatus",
	blobDatabase: "DependencyStatus",
};

const syncRunDto: Descriptor<SyncRunDto> = {
	id: "number",
	trigger: "SyncTrigger",
	status: "SyncRunStatus",
	startedAt: "string",
	finishedAt: "string | null",
	dailyUpserts: "number",
	activitiesAdded: "number",
	error: "string | null",
};

const TS_TYPES: Record<keyof typeof wireContract.types, Record<string, string>> = {
	StatusResponse: statusResponse,
	SyncRunDto: syncRunDto,
};

describe("wire contract", () => {
	it.each(Object.entries(wireContract.enums))("lists the %s members exactly as the TypeScript array", (name, members) => {
		expect(TS_ENUMS[name as keyof typeof TS_ENUMS]).toEqual(members);
	});

	it.each(Object.entries(wireContract.types))("describes %s exactly as the TypeScript interface", (name, shape) => {
		expect(TS_TYPES[name as keyof typeof TS_TYPES]).toEqual(shape);
	});
});
