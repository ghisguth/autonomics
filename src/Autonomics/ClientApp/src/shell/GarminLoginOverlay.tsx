import * as Dialog from "@radix-ui/react-dialog";
import { useQueryClient } from "@tanstack/react-query";
import { X } from "lucide-react";
import { useEffect, useState } from "react";
import { loginGarmin, verifyGarminMfa } from "../api/client";
import { queryKeys } from "../api/queries";
import type { GarminLoginResponse } from "../api/types";
import { overlayClass } from "../components/Sheet";
import { useOnlineStatus } from "../offline/useOnlineStatus";
import { GarminLoginPanel } from "./GarminLoginPanel";
import { loginFailureMessage, MFA_EXPIRED_MESSAGE, secondsUntil, type LoginStep } from "./garminLogin";

interface Challenge {
	id: string;
	expiresAt: string;
}

const TICK_MS = 1000;

/**
 * The login flow, mounted only while the dialog is open. The password and the code pass through plain async handlers
 * (never `useMutation`, whose cache keeps its variables); the challenge id lives only in this component's state.
 */
function LoginFlow({ onClose }: { onClose: () => void }) {
	const online = useOnlineStatus();
	const queryClient = useQueryClient();
	const [step, setStep] = useState<LoginStep>("password");
	const [pending, setPending] = useState(false);
	const [error, setError] = useState<string | null>(null);
	const [challenge, setChallenge] = useState<Challenge | null>(null);
	const [secondsLeft, setSecondsLeft] = useState<number | null>(null);

	useEffect(() => {
		// While a code is being verified the server decides; the countdown waits.
		if (step !== "mfa" || !challenge || pending) {
			return;
		}

		const timer = window.setInterval(() => {
			const left = secondsUntil(challenge.expiresAt, Date.now());
			if (left <= 0) {
				setChallenge(null);
				setSecondsLeft(null);
				setStep("password");
				setError(MFA_EXPIRED_MESSAGE);
				return;
			}

			setSecondsLeft(left);
		}, TICK_MS);
		return () => window.clearInterval(timer);
	}, [step, challenge, pending]);

	function accept(result: GarminLoginResponse) {
		if (result.status === "connected") {
			setChallenge(null);
			setSecondsLeft(null);
			setStep("connected");
			setError(null);
		} else if (result.status === "mfaPending" && result.challengeId && result.challengeExpiresAt) {
			setChallenge({ id: result.challengeId, expiresAt: result.challengeExpiresAt });
			setSecondsLeft(secondsUntil(result.challengeExpiresAt, Date.now()));
			setStep("mfa");
		} else {
			setError("Garmin answered in a way this app does not understand.");
		}
	}

	async function attempt(call: () => Promise<GarminLoginResponse>) {
		const fromMfa = step === "mfa";
		setPending(true);
		setError(null);
		try {
			accept(await call());
		} catch (failure) {
			setError(loginFailureMessage(failure));

			// A challenge allows one attempt: after any failed code the login starts over.
			if (fromMfa) {
				setChallenge(null);
				setSecondsLeft(null);
				setStep("password");
			}
		} finally {
			setPending(false);
			void queryClient.invalidateQueries({ queryKey: queryKeys.garminAuth() });
			void queryClient.invalidateQueries({ queryKey: ["sync-runs"] });
		}
	}

	return (
		<GarminLoginPanel
			step={step}
			pending={pending}
			offline={!online}
			error={error}
			secondsLeft={secondsLeft}
			onSubmitPassword={(password) => void attempt(() => loginGarmin(password))}
			onSubmitCode={(code) => {
				if (challenge) {
					void attempt(() => verifyGarminMfa(challenge.id, code));
				}
			}}
			onClose={onClose}
		/>
	);
}

interface GarminLoginOverlayProps {
	open: boolean;
	onOpenChange: (open: boolean) => void;
}

/** The modal around the login flow; closing it drops every step, error and challenge. */
export function GarminLoginOverlay({ open, onOpenChange }: GarminLoginOverlayProps) {
	return (
		<Dialog.Root open={open} onOpenChange={onOpenChange}>
			<Dialog.Portal>
				<Dialog.Overlay className={overlayClass} />
				<Dialog.Content className="bg-surface border-hairline text-primary fixed top-1/2 left-1/2 z-50 flex w-[calc(100vw-2rem)] max-w-sm -translate-x-1/2 -translate-y-1/2 flex-col gap-3 rounded-lg border p-4 shadow-lg">
					<div className="flex items-start justify-between gap-2">
						<Dialog.Title className="text-lg font-semibold">Log in to Garmin</Dialog.Title>
						<Dialog.Close aria-label="Close dialog" className="text-muted hover:text-primary hover:bg-surface-muted inline-flex h-11 w-11 items-center justify-center rounded-md sm:h-9 sm:w-9">
							<X className="h-4 w-4" aria-hidden />
						</Dialog.Close>
					</div>
					<Dialog.Description className="text-muted text-sm">Your password is sent to Garmin once and is never stored by this app.</Dialog.Description>
					<LoginFlow onClose={() => onOpenChange(false)} />
				</Dialog.Content>
			</Dialog.Portal>
		</Dialog.Root>
	);
}
