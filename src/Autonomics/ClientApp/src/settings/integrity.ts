import type { ApiError } from "../api/client";

/** The problem title without its trailing period: the server titles keep their period, the joined sentence reads once. */
export function integrityTitle(error: ApiError): string {
	return (error.title ?? `HTTP ${error.status}`).replace(/\.$/, "");
}

/** The `title: detail` message of a reprocess-integrity problem, shared by the save and the delete. */
export function integrityText(error: ApiError): string {
	return error.detail === null ? integrityTitle(error) : `${integrityTitle(error)}: ${error.detail}`;
}
