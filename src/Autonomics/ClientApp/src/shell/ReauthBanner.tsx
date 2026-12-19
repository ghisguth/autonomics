import { useQuery } from "@tanstack/react-query";
import { CircleX, Info, TriangleAlert, type LucideIcon } from "lucide-react";
import { useState } from "react";
import { garminAuthQuery } from "../api/queries";
import type { GarminAuthStatusResponse } from "../api/types";
import { OFFLINE_TITLE, useOnlineStatus } from "../offline/useOnlineStatus";
import { GarminLoginOverlay } from "./GarminLoginOverlay";

/** Why a login failed, by the failure name the API stores; an unknown name is shown as is. */
const reasons: Record<string, string> = {
	InvalidCredentials: "wrong password",
	MfaRejected: "the MFA code was rejected",
	MfaExpired: "the MFA code expired",
	RateLimited: "Garmin is rate limiting logins",
	Blocked: "Garmin blocked the request",
	Outage: "Garmin is down",
	Rejected: "Garmin refused the token exchange",
	Unexpected: "Garmin answered in an unexpected way",
	TokensUnreadable: "the stored tokens cannot be read",
};

interface Look {
	icon: LucideIcon;
	tone: string;
	text: string;
	login: boolean;
	/** The button label. */
	action?: string;
}

function lookOf(auth: GarminAuthStatusResponse): Look | null {
	switch (auth.status) {
		case "connected":
			return null;
		case "notConfigured":
			return { icon: Info, tone: "text-muted", text: "Garmin is not configured: no e-mail is set.", login: false };
		case "expired":
			// No session row was ever written (updatedAt stays null until the first transition): never connected, not expired.
			if (auth.updatedAt === null) {
				return { icon: Info, tone: "text-muted", text: "Garmin is not connected yet. Connect Garmin to start syncing.", login: true, action: "Connect Garmin" };
			}
			return { icon: TriangleAlert, tone: "text-caution", text: "Garmin session expired. Log in to resume syncing.", login: true };
		case "mfaPending":
			return { icon: TriangleAlert, tone: "text-caution", text: "Garmin login is waiting for an MFA code.", login: true };
		case "failed":
			return { icon: CircleX, tone: "text-bad", text: `Garmin login failed: ${auth.lastError ? (reasons[auth.lastError] ?? auth.lastError) : "no reason was recorded"}.`, login: true };
	}
}

interface ReauthBannerViewProps {
	/** The connection state, or `undefined` while it is loading or could not be read. */
	auth: GarminAuthStatusResponse | undefined;
	/** Disables the login button while the server cannot be reached. */
	offline?: boolean;
	onLogin: () => void;
}

/** A full-width row that says the Garmin session needs the user, with a Log in button where logging in can help. Nothing while connected. */
export function ReauthBannerView({ auth, offline = false, onLogin }: ReauthBannerViewProps) {
	const look = auth ? lookOf(auth) : null;
	if (!look) {
		return null;
	}

	const Icon = look.icon;
	return (
		<section aria-label="Garmin connection" className="border-hairline bg-surface-muted border-t">
			<div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-3 gap-y-1 px-4 py-1 text-sm">
				<Icon className={`h-4 w-4 shrink-0 ${look.tone}`} aria-hidden />
				<span className="text-secondary mr-auto">{look.text}</span>
				{look.login && (
					<button
						type="button"
						disabled={offline}
						title={offline ? OFFLINE_TITLE : undefined}
						className="bg-brand text-background focus-visible:outline-brand inline-flex h-11 items-center rounded-md px-3 text-sm font-medium outline-none focus-visible:outline-2 disabled:cursor-not-allowed disabled:opacity-50 sm:h-9"
						onClick={onLogin}
					>
						{look.action ?? "Log in"}
					</button>
				)}
			</div>
		</section>
	);
}

/** Reads the Garmin connection state (re-read every minute) and opens the login dialog; the dialog outlives the banner, so it can show "connected". */
export function ReauthBanner() {
	const online = useOnlineStatus();
	const { data } = useQuery(garminAuthQuery());
	const [open, setOpen] = useState(false);
	return (
		<>
			<ReauthBannerView auth={data} offline={!online} onLogin={() => setOpen(true)} />
			<GarminLoginOverlay open={open} onOpenChange={setOpen} />
		</>
	);
}
