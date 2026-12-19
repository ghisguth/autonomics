import { CheckCircle2 } from "lucide-react";
import type { FormEvent } from "react";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import { formatCountdown, type LoginStep } from "./garminLogin";

export interface GarminLoginPanelProps {
	step: LoginStep;
	/** A request is on its way: the submit button is disabled. */
	pending: boolean;
	/** Disables the submit buttons while the server cannot be reached. */
	offline?: boolean;
	/** What went wrong with the last attempt, or `null`. */
	error: string | null;
	/** Whole seconds until the MFA challenge is dropped; only read on the `mfa` step. */
	secondsLeft: number | null;
	onSubmitPassword: (password: string) => void;
	onSubmitCode: (code: string) => void;
	onClose: () => void;
}

const inputClass = "border-hairline-strong bg-background text-primary focus-visible:outline-brand h-11 w-full rounded-md border px-3 text-sm focus-visible:outline-2 sm:h-9";
const buttonClass = "bg-brand text-background inline-flex h-11 items-center justify-center rounded-md px-4 text-sm font-medium disabled:cursor-not-allowed disabled:opacity-50 sm:h-9";

/**
 * The secret is read from the uncontrolled input once, on submit, and the form is reset before the callback runs, so the
 * value lives in no React state and no DOM field afterwards.
 */
function readOnce(event: FormEvent<HTMLFormElement>, field: string, send: (value: string) => void) {
	event.preventDefault();
	const form = event.currentTarget;
	const value = new FormData(form).get(field);
	form.reset();
	if (typeof value === "string" && value !== "") {
		send(value);
	}
}

/** The content of the Garmin login dialog for one step: the password, the MFA code with its countdown, or the confirmation. */
export function GarminLoginPanel({ step, pending, offline = false, error, secondsLeft, onSubmitPassword, onSubmitCode, onClose }: GarminLoginPanelProps) {
	return (
		<div className="flex flex-col gap-3">
			{step === "password" && (
				<form className="flex flex-col gap-3" onSubmit={(event) => readOnce(event, "password", onSubmitPassword)}>
					<label className="text-secondary flex flex-col gap-1 text-sm" htmlFor="garmin-password">
						Password
						<input id="garmin-password" name="password" type="password" autoComplete="current-password" required className={inputClass} />
					</label>
					<button type="submit" disabled={pending || offline} title={offline ? OFFLINE_TITLE : undefined} className={buttonClass}>
						{pending ? "Logging in…" : "Log in"}
					</button>
				</form>
			)}
			{step === "mfa" && (
				<form className="flex flex-col gap-3" onSubmit={(event) => readOnce(event, "code", onSubmitCode)}>
					<label className="text-secondary flex flex-col gap-1 text-sm" htmlFor="garmin-mfa-code">
						MFA code
						<input id="garmin-mfa-code" name="code" type="text" inputMode="numeric" autoComplete="one-time-code" required className={inputClass} />
					</label>
					{secondsLeft !== null && <p className="text-muted text-sm tabular-nums">Code expires in {formatCountdown(secondsLeft)}</p>}
					<button type="submit" disabled={pending || offline} title={offline ? OFFLINE_TITLE : undefined} className={buttonClass}>
						{pending ? "Verifying…" : "Verify"}
					</button>
				</form>
			)}
			{step === "connected" && (
				<div className="flex flex-col gap-3">
					<p className="text-good flex items-center gap-2 text-sm">
						<CheckCircle2 className="h-4 w-4 shrink-0" aria-hidden />
						<span>Connected to Garmin.</span>
					</p>
					<button type="button" className={buttonClass} onClick={onClose}>
						Close
					</button>
				</div>
			)}
			{error && (
				<p role="alert" className="text-bad text-sm">
					{error}
				</p>
			)}
		</div>
	);
}
