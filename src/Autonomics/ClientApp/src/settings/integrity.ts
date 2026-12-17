import type { QueryClient } from "@tanstack/react-query";
import type { ApiError } from "../api/client";
import { queryKeys } from "../api/queries";

/** The problem title without its trailing period: the server titles keep their period, the joined sentence reads once. */
export function integrityTitle(error: ApiError): string {
	return (error.title ?? `HTTP ${error.status}`).replace(/\.$/, "");
}

/** The `title: detail` message of a reprocess-integrity problem, shared by the save and the delete. */
export function integrityText(error: ApiError): string {
	return error.detail === null ? integrityTitle(error) : `${integrityTitle(error)}: ${error.detail}`;
}

/** The message a stored write's reprocess-integrity 500 shows: the write is stored, and the reprocess is the separate Apply action. */
export function storedWriteFailedText(error: ApiError): string {
	return `Saved. Reprocessing failed: ${integrityTitle(error)}. Use Apply to activities below to retry.`;
}

/** The recovery refresh after a stored write whose reprocess failed: every query the stored write may have changed; the activity projections did not change, so they are not invalidated. */
export async function refreshStoredWrite(queryClient: QueryClient): Promise<void> {
	await Promise.all([
		queryClient.invalidateQueries({ queryKey: queryKeys.settings() }),
		queryClient.invalidateQueries({ queryKey: queryKeys.hrZones() }),
		queryClient.invalidateQueries({ queryKey: queryKeys.throttle() }),
		queryClient.invalidateQueries({ queryKey: queryKeys.bodyGoals() }),
	]);
}
