// Wire types mirroring Autonomics.Models (C#). They are locked to wireContract.json, which a C# test compares with the
// models and wireContract.test.ts compares with these types. After changing a DTO or enum, follow the `cp` command the
// C# test WireContractTests prints, then `make format`.

export const DEPENDENCY_STATUSES = ["notConfigured", "reachable", "unreachable"] as const;
export type DependencyStatus = (typeof DEPENDENCY_STATUSES)[number];

export const FITINDEX_KINDS = ["scale", "tape"] as const;
export type FitIndexKind = (typeof FITINDEX_KINDS)[number];

export const HR_ZONE_METHODS = ["percentMax", "hrr", "garmin"] as const;
export type HrZoneMethod = (typeof HR_ZONE_METHODS)[number];

export const REPROCESS_SCOPES = ["daily", "body", "activities"] as const;
export type ReprocessScope = (typeof REPROCESS_SCOPES)[number];

export const SYNC_RUN_STATUSES = ["running", "succeeded", "failed", "skipped", "stub"] as const;
export type SyncRunStatus = (typeof SYNC_RUN_STATUSES)[number];

export const SYNC_TRIGGERS = ["schedule", "manual", "catchUp"] as const;
export type SyncTrigger = (typeof SYNC_TRIGGERS)[number];

export const WORKOUT_TYPES = ["threshold", "intervals", "vo2max", "sprint", "longZ2", "baseRecovery", "trail", "other"] as const;
export type WorkoutType = (typeof WORKOUT_TYPES)[number];

export interface StatusResponse {
	application: string;
	version: string;
	environment: string;
	serverTimeUtc: string;
	database: DependencyStatus;
	blobDatabase: DependencyStatus;
}

export interface SyncRunDto {
	id: number;
	trigger: SyncTrigger;
	status: SyncRunStatus;
	startedAt: string;
	finishedAt: string | null;
	dailyUpserts: number;
	activitiesAdded: number;
	error: string | null;
}

export interface ThrottleSettings {
	minimumSignals: number;
}

export interface RunClassificationRule {
	name: string;
	workoutType: WorkoutType;
	typeKeys: string[];
	minDistanceM: number | null;
	maxDistanceM: number | null;
	minDurationS: number | null;
	maxDurationS: number | null;
	minElevationGainMPerKm: number | null;
	maxElevationGainMPerKm: number | null;
	zone: number | null;
	minZoneS: number | null;
	structuredWorkout: boolean | null;
	namePattern: string | null;
}

export interface RunClassificationSettings {
	rules: RunClassificationRule[];
}

export interface TargetSettings {
	weightMinKg: number | null;
	weightMaxKg: number | null;
	leanMassFloorKg: number | null;
}

export interface SettingsDto {
	throttle: ThrottleSettings;
	runClassification: RunClassificationSettings;
	targets: TargetSettings;
	updatedAt: string | null;
}

export interface HrZoneProfileDto {
	id: number;
	validFrom: string;
	method: HrZoneMethod;
	maxHrBpm: number;
	restingHrBpm: number;
	z1Floor: number;
	z2Floor: number;
	z3Floor: number;
	z4Floor: number;
	z5Floor: number;
	note: string | null;
}

export interface NewHrZoneProfile {
	validFrom: string;
	method: HrZoneMethod;
	maxHrBpm: number;
	restingHrBpm: number;
	z1Floor: number | null;
	z2Floor: number | null;
	z3Floor: number | null;
	z4Floor: number | null;
	z5Floor: number | null;
	note: string | null;
}

export interface ReprocessRequest {
	from: string | null;
	to: string | null;
	scope: ReprocessScope | null;
}

export interface ReprocessResponse {
	from: string | null;
	to: string | null;
	dailyWellnessRows: number | null;
	bodyMeasurementRows: number | null;
	activityRows: number | null;
}

export interface FitIndexUploadResponse {
	uploadId: number;
	kind: FitIndexKind;
	filename: string;
	sha256: string;
	alreadyStored: boolean;
	readings: number;
	bodyMeasurementRows: number;
}
