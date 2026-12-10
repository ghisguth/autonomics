import { ApiError, describeError } from "../api/client";

/** The three steps of the login dialog. */
export type LoginStep = "password" | "mfa" | "connected";

const PROBLEM_PREFIX = "urn:autonomics:problem:garmin-";

export const MFA_EXPIRED_MESSAGE = "The MFA code expired. Log in again.";

/** What the dialog says about a failed attempt, and whether the attempt is over (back to the password step). */
export interface LoginFailure {
	message: string;
	restart: boolean;
}

/** Fixed sentences per problem kind, never text from Garmin; `restart` is true where the one-attempt MFA challenge is gone. */
const failures: Record<string, LoginFailure> = {
	"invalid-credentials": { message: "Garmin rejected the password.", restart: false },
	"mfa-rejected": { message: "Garmin rejected the code. Log in again.", restart: true },
	"mfa-expired": { message: MFA_EXPIRED_MESSAGE, restart: true },
	"rate-limited": { message: "Garmin is limiting logins right now; wait before trying again.", restart: false },
	blocked: { message: "Garmin is limiting logins right now; wait before trying again.", restart: false },
	"not-configured": { message: "Garmin is not configured: no e-mail is set.", restart: false },
	rejected: { message: "Garmin refused the token exchange.", restart: false },
	unexpected: { message: "Garmin answered in a way this app does not understand.", restart: false },
};

/** Maps a failed login or MFA request by its problem type; anything unknown is described by its title. */
export function loginFailure(error: unknown): LoginFailure {
	if (error instanceof ApiError && error.type?.startsWith(PROBLEM_PREFIX)) {
		const known = failures[error.type.slice(PROBLEM_PREFIX.length)];
		if (known) {
			return known;
		}
	}

	return { message: describeError(error), restart: false };
}

/** Whole seconds from `nowMs` until `instant`, rounded up and never negative. */
export function secondsUntil(instant: string, nowMs: number): number {
	return Math.max(0, Math.ceil((new Date(instant).getTime() - nowMs) / 1000));
}

/** Seconds as `m:ss`. */
export function formatCountdown(seconds: number): string {
	return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
}
