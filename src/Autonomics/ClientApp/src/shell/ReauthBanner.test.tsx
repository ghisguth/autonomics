import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { GarminAuthStatusResponse } from "../api/types";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import { renderWithProviders } from "../test/renderWithProviders";
import { ReauthBanner, ReauthBannerView } from "./ReauthBanner";
import { answerByPath, authStatus, json } from "./testFixtures";

function renderView(auth: GarminAuthStatusResponse | undefined, onLogin = vi.fn()) {
	renderWithProviders(<ReauthBannerView auth={auth} onLogin={onLogin} />);
	return onLogin;
}

describe("ReauthBannerView", () => {
	it("shows nothing while connected, while loading and when the state could not be read", () => {
		renderView(authStatus({ status: "connected" }));
		expect(screen.queryByRole("region", { name: "Garmin connection" })).not.toBeInTheDocument();

		renderView(undefined);
		expect(screen.queryByRole("region", { name: "Garmin connection" })).not.toBeInTheDocument();
	});

	it("says Garmin is not configured, with no button", () => {
		renderView(authStatus({ status: "notConfigured" }));

		const region = screen.getByRole("region", { name: "Garmin connection" });
		expect(within(region).getByText("Garmin is not configured: no e-mail is set.")).toBeInTheDocument();
		expect(within(region).queryByRole("button")).not.toBeInTheDocument();
		expect(region.querySelector("svg")).toHaveClass("text-muted");
		expect(region).toHaveClass("bg-surface-muted", "border-hairline");
	});

	it("asks to log in when the session expired", async () => {
		const onLogin = renderView(authStatus({ status: "expired" }));

		const region = screen.getByRole("region", { name: "Garmin connection" });
		expect(within(region).getByText("Garmin session expired. Log in to resume syncing.")).toBeInTheDocument();
		expect(region.querySelector("svg")).toHaveClass("text-caution");
		await userEvent.setup().click(within(region).getByRole("button", { name: "Log in" }));
		expect(onLogin).toHaveBeenCalledTimes(1);
	});

	it("says Garmin is not connected yet when no session was ever stored", async () => {
		const onLogin = renderView(authStatus({ status: "expired", updatedAt: null }));

		const region = screen.getByRole("region", { name: "Garmin connection" });
		expect(within(region).getByText("Garmin is not connected yet. Connect Garmin to start syncing.")).toBeInTheDocument();
		expect(within(region).queryByText(/session expired/)).not.toBeInTheDocument();
		await userEvent.setup().click(within(region).getByRole("button", { name: "Connect Garmin" }));
		expect(onLogin).toHaveBeenCalledTimes(1);
	});

	it("offers to start over while a login waits for its MFA code", () => {
		renderView(authStatus({ status: "mfaPending" }));

		const region = screen.getByRole("region", { name: "Garmin connection" });
		expect(within(region).getByText("Garmin login is waiting for an MFA code.")).toBeInTheDocument();
		expect(within(region).getByRole("button", { name: "Log in" })).toBeInTheDocument();
		expect(region.querySelector("svg")).toHaveClass("text-caution");
	});

	it.each([
		["InvalidCredentials", "Garmin login failed: wrong password."],
		["MfaRejected", "Garmin login failed: the MFA code was rejected."],
		["MfaExpired", "Garmin login failed: the MFA code expired."],
		["RateLimited", "Garmin login failed: Garmin is rate limiting logins."],
		["Blocked", "Garmin login failed: Garmin blocked the request."],
		["Outage", "Garmin login failed: Garmin is down."],
		["Rejected", "Garmin login failed: Garmin refused the token exchange."],
		["Unexpected", "Garmin login failed: Garmin answered in an unexpected way."],
		["TokensUnreadable", "Garmin login failed: the stored tokens cannot be read."],
		["SomethingNew", "Garmin login failed: SomethingNew."],
		[null, "Garmin login failed: no reason was recorded."],
	])("explains a failed login (%s)", (lastError, text) => {
		renderView(authStatus({ status: "failed", lastError }));

		const region = screen.getByRole("region", { name: "Garmin connection" });
		expect(within(region).getByText(text)).toBeInTheDocument();
		expect(within(region).getByRole("button", { name: "Log in" })).toBeInTheDocument();
		expect(region.querySelector("svg")).toHaveClass("text-bad");
	});

	it("disables the login button with the offline title when offline", () => {
		renderWithProviders(<ReauthBannerView auth={authStatus({ status: "expired" })} offline onLogin={vi.fn()} />);

		const button = screen.getByRole("button", { name: "Log in" });
		expect(button).toBeDisabled();
		expect(button).toHaveAttribute("title", OFFLINE_TITLE);
	});
});

describe("ReauthBanner", () => {
	afterEach(() => vi.restoreAllMocks());

	it("reads the state from the auth route and opens the login dialog from its button", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(answerByPath({ "auth/garmin/status": () => json(authStatus({ status: "expired" })) }));

		renderWithProviders(<ReauthBanner />);
		await userEvent.setup().click(await screen.findByRole("button", { name: "Log in" }));

		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/auth/garmin/status");
		expect(await screen.findByRole("dialog", { name: "Log in to Garmin" })).toBeInTheDocument();
	});

	it("shows no banner when the state cannot be read", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response("{}", { status: 503 }));

		renderWithProviders(<ReauthBanner />);

		await vi.waitFor(() => expect(fetchMock).toHaveBeenCalled());
		expect(screen.queryByRole("region", { name: "Garmin connection" })).not.toBeInTheDocument();
	});
});
