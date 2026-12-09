// Wire types mirroring Autonomics.Models (C#). They are locked to wireContract.json, which a C# test compares with the
// models and wireContract.test.ts compares with these types. After changing a DTO or enum, follow the `cp` command the
// C# test WireContractTests prints, then `make format`.

export const DEPENDENCY_STATUSES = ["notConfigured", "reachable", "unreachable"] as const;
export type DependencyStatus = (typeof DEPENDENCY_STATUSES)[number];

export const SYNC_RUN_STATUSES = ["running", "succeeded", "failed", "skipped", "stub"] as const;
export type SyncRunStatus = (typeof SYNC_RUN_STATUSES)[number];

export const SYNC_TRIGGERS = ["schedule", "manual", "catchUp"] as const;
export type SyncTrigger = (typeof SYNC_TRIGGERS)[number];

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
