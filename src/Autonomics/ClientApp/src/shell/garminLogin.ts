import { ApiError, describeError } from "../api/client";

/** The three steps of the login dialog. */
export type LoginStep = "password" | "mfa" | "connected";

const PROBLEM_PREFIX = "urn:autonomics:problem:garmin-";

export const MFA_EXPIRED_MESSAGE = "The MFA code expired. Log in again.";

/** Fixed sentences per problem kind, never text from Garmin. */
const messages: Record<string, string> = {
	"invalid-credentials": "Garmin rejected the password.",
	"mfa-rejected": "Garmin rejected the code. Log in again.",
	"mfa-expired": MFA_EXPIRED_MESSAGE,
	"rate-limited": "Garmin is limiting logins right now; wait before trying again.",
	blocked: "Garmin is limiting logins right now; wait before trying again.",
	outage: "Garmin is down; try again later.",
	"not-configured": "Garmin is not configured: no e-mail is set.",
	rejected: "Garmin refused the token exchange.",
	unexpected: "Garmin answered in a way this app does not understand.",
};

/** What the dialog says about a failed login or MFA request, by its problem type; anything unknown is described by its title. */
export function loginFailureMessage(error: unknown): string {
	if (error instanceof ApiError && error.type?.startsWith(PROBLEM_PREFIX)) {
		const known = messages[error.type.slice(PROBLEM_PREFIX.length)];
		if (known) {
			return known;
		}
	}

	return describeError(error);
}

/** Whole seconds from `nowMs` until `instant`, rounded up and never negative. */
export function secondsUntil(instant: string, nowMs: number): number {
	return Math.max(0, Math.ceil((new Date(instant).getTime() - nowMs) / 1000));
}

/** Seconds as `m:ss`. */
export function formatCountdown(seconds: number): string {
	return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
}
