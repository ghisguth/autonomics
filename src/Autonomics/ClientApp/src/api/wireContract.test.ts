import { describe, expect, it } from "vitest";

import {
	DEPENDENCY_STATUSES,
	FITINDEX_KINDS,
	HR_ZONE_METHODS,
	REPROCESS_SCOPES,
	SYNC_RUN_STATUSES,
	SYNC_TRIGGERS,
	WORKOUT_TYPES,
	type DependencyStatus,
	type FitIndexKind,
	type FitIndexUploadResponse,
	type HrZoneMethod,
	type HrZoneProfileDto,
	type NewHrZoneProfile,
	type ReprocessRequest,
	type ReprocessResponse,
	type ReprocessScope,
	type RunClassificationRule,
	type RunClassificationSettings,
	type SettingsDto,
	type StatusResponse,
	type SyncRunDto,
	type SyncRunStatus,
	type SyncTrigger,
	type TargetSettings,
	type ThrottleSettings,
	type WorkoutType,
} from "./types";
import wireContract from "./wireContract.json";

// The wire type string of a TypeScript field; a field whose type is not listed here cannot be described and fails tsc.
// The interface branches match structurally, so each interface must keep a property no other one has (or none of its
// siblings may be assignable to it).
type BaseWireType<T> = [T] extends [readonly (infer U)[]]
	? `${BaseWireType<U>}[]`
	: [T] extends [DependencyStatus]
		? "DependencyStatus"
		: [T] extends [FitIndexKind]
			? "FitIndexKind"
			: [T] extends [HrZoneMethod]
				? "HrZoneMethod"
				: [T] extends [ReprocessScope]
					? "ReprocessScope"
					: [T] extends [SyncRunStatus]
						? "SyncRunStatus"
						: [T] extends [SyncTrigger]
							? "SyncTrigger"
							: [T] extends [WorkoutType]
								? "WorkoutType"
								: [T] extends [string]
									? "string"
									: [T] extends [number]
										? "number"
										: [T] extends [boolean]
											? "boolean"
											: [T] extends [ThrottleSettings]
												? "ThrottleSettings"
												: [T] extends [RunClassificationSettings]
													? "RunClassificationSettings"
													: [T] extends [TargetSettings]
														? "TargetSettings"
														: [T] extends [RunClassificationRule]
															? "RunClassificationRule"
															: never;

type WireType<T> = null extends T ? `${BaseWireType<Exclude<T, null>>} | null` : BaseWireType<T>;

type Descriptor<T> = { [K in keyof T]-?: WireType<T[K]> };

const TS_ENUMS: Record<keyof typeof wireContract.enums, readonly string[]> = {
	DependencyStatus: DEPENDENCY_STATUSES,
	FitIndexKind: FITINDEX_KINDS,
	HrZoneMethod: HR_ZONE_METHODS,
	ReprocessScope: REPROCESS_SCOPES,
	SyncRunStatus: SYNC_RUN_STATUSES,
	SyncTrigger: SYNC_TRIGGERS,
	WorkoutType: WORKOUT_TYPES,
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

const throttleSettings: Descriptor<ThrottleSettings> = { minimumSignals: "number" };

const runClassificationRule: Descriptor<RunClassificationRule> = {
	name: "string",
	workoutType: "WorkoutType",
	typeKeys: "string[]",
	minDistanceM: "number | null",
	maxDistanceM: "number | null",
	minDurationS: "number | null",
	maxDurationS: "number | null",
	minElevationGainMPerKm: "number | null",
	maxElevationGainMPerKm: "number | null",
	zone: "number | null",
	minZoneS: "number | null",
	structuredWorkout: "boolean | null",
	namePattern: "string | null",
};

const runClassificationSettings: Descriptor<RunClassificationSettings> = { rules: "RunClassificationRule[]" };

const targetSettings: Descriptor<TargetSettings> = {
	weightMinKg: "number | null",
	weightMaxKg: "number | null",
	leanMassFloorKg: "number | null",
};

const settingsDto: Descriptor<SettingsDto> = {
	throttle: "ThrottleSettings",
	runClassification: "RunClassificationSettings",
	targets: "TargetSettings",
	updatedAt: "string | null",
};

const hrZoneProfileDto: Descriptor<HrZoneProfileDto> = {
	id: "number",
	validFrom: "string",
	method: "HrZoneMethod",
	maxHrBpm: "number",
	restingHrBpm: "number",
	z1Floor: "number",
	z2Floor: "number",
	z3Floor: "number",
	z4Floor: "number",
	z5Floor: "number",
	note: "string | null",
};

const newHrZoneProfile: Descriptor<NewHrZoneProfile> = {
	validFrom: "string",
	method: "HrZoneMethod",
	maxHrBpm: "number",
	restingHrBpm: "number",
	z1Floor: "number | null",
	z2Floor: "number | null",
	z3Floor: "number | null",
	z4Floor: "number | null",
	z5Floor: "number | null",
	note: "string | null",
};

const reprocessRequest: Descriptor<ReprocessRequest> = {
	from: "string | null",
	to: "string | null",
	scope: "ReprocessScope | null",
};

const reprocessResponse: Descriptor<ReprocessResponse> = {
	from: "string | null",
	to: "string | null",
	dailyWellnessRows: "number | null",
	bodyMeasurementRows: "number | null",
	activityRows: "number | null",
};

const fitIndexUploadResponse: Descriptor<FitIndexUploadResponse> = {
	uploadId: "number",
	kind: "FitIndexKind",
	filename: "string",
	sha256: "string",
	alreadyStored: "boolean",
	readings: "number",
	bodyMeasurementRows: "number",
};

const TS_TYPES: Record<keyof typeof wireContract.types, Record<string, string>> = {
	FitIndexUploadResponse: fitIndexUploadResponse,
	HrZoneProfileDto: hrZoneProfileDto,
	NewHrZoneProfile: newHrZoneProfile,
	ReprocessRequest: reprocessRequest,
	ReprocessResponse: reprocessResponse,
	RunClassificationRule: runClassificationRule,
	RunClassificationSettings: runClassificationSettings,
	SettingsDto: settingsDto,
	StatusResponse: statusResponse,
	SyncRunDto: syncRunDto,
	TargetSettings: targetSettings,
	ThrottleSettings: throttleSettings,
};

describe("wire contract", () => {
	it.each(Object.entries(wireContract.enums))("lists the %s members exactly as the TypeScript array", (name, members) => {
		expect(TS_ENUMS[name as keyof typeof TS_ENUMS]).toEqual(members);
	});

	it.each(Object.entries(wireContract.types))("describes %s exactly as the TypeScript interface", (name, shape) => {
		expect(TS_TYPES[name as keyof typeof TS_TYPES]).toEqual(shape);
	});
});
