// Wire types mirroring Autonomics.Models (C#). The wire-contract lock (wireContract.json + tests on both sides) arrives
// with the M1 task; until then keep these in step with the DTOs by hand.

export type DependencyStatus = "notConfigured" | "reachable" | "unreachable";

export interface StatusResponse {
	application: string;
	version: string;
	environment: string;
	serverTimeUtc: string;
	database: DependencyStatus;
	blobDatabase: DependencyStatus;
}
