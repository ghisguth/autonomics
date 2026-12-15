import { QueryClient } from "@tanstack/react-query";
import { act, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import { renderWithProviders } from "../test/renderWithProviders";
import { GarminLoginOverlay } from "./GarminLoginOverlay";
import { answerByPath, json, problem } from "./testFixtures";

const LOGIN = "/autonomics/api/auth/garmin/login";
const MFA = "/autonomics/api/auth/garmin/mfa";
const PASSWORD = "PASSWORD-SENTINEL-4f1c";
const CHALLENGE = "CHALLENGE-FROM-SERVER";

function postedTo(fetchMock: ReturnType<typeof vi.spyOn>, url: string): unknown[] {
	return fetchMock.mock.calls.filter((call: unknown[]) => call[0] === url).map((call: unknown[]) => JSON.parse(String((call[1] as RequestInit).body)));
}

function mount(client: QueryClient = createQueryClient(false), onOpenChange = vi.fn()) {
	renderWithProviders(<GarminLoginOverlay open onOpenChange={onOpenChange} />, "/", client);
	return { client, onOpenChange };
}

async function logIn(user: ReturnType<typeof userEvent.setup>, password = PASSWORD) {
	await user.type(screen.getByLabelText("Password"), password);
	await user.click(screen.getByRole("button", { name: "Log in" }));
}

describe("GarminLoginOverlay", () => {
	afterEach(() => {
		vi.restoreAllMocks();
		vi.useRealTimers();
	});

	it("goes from the password to the MFA code to connected, sending each once to its route", async () => {
		const expires = new Date(Date.now() + 5 * 60_000).toISOString();
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(
			answerByPath({
				"auth/garmin/login": () => json({ status: "mfaPending", challengeId: CHALLENGE, challengeExpiresAt: expires }),
				"auth/garmin/mfa": () => json({ status: "connected", challengeId: null, challengeExpiresAt: null }),
			}),
		);
		const { client } = mount();
		const invalidate = vi.spyOn(client, "invalidateQueries");
		const user = userEvent.setup();

		expect(screen.getByRole("dialog", { name: "Log in to Garmin" })).toBeInTheDocument();
		await logIn(user);
		await user.type(await screen.findByLabelText("MFA code"), "123456");
		await user.click(screen.getByRole("button", { name: "Verify" }));

		expect(await screen.findByText("Connected to Garmin.")).toBeInTheDocument();
		expect(postedTo(fetchMock, LOGIN)).toEqual([{ password: PASSWORD }]);
		expect(postedTo(fetchMock, MFA)).toEqual([{ challengeId: CHALLENGE, code: "123456" }]);
		const keys = invalidate.mock.calls.map((call) => JSON.stringify(call[0]?.queryKey));
		expect(keys.filter((key) => key === '["garmin-auth"]')).toHaveLength(2);
		expect(keys.filter((key) => key === '["sync-runs"]')).toHaveLength(2);
	});

	it("goes back to the password step when the code is rejected, because a challenge allows one attempt", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(
			answerByPath({
				"auth/garmin/login": () => json({ status: "mfaPending", challengeId: CHALLENGE, challengeExpiresAt: new Date(Date.now() + 300_000).toISOString() }),
				"auth/garmin/mfa": () => problem(422, "urn:autonomics:problem:garmin-mfa-rejected", "Garmin rejected the MFA code."),
			}),
		);
		mount();
		const user = userEvent.setup();

		await logIn(user);
		await user.type(await screen.findByLabelText("MFA code"), "000000");
		await user.click(screen.getByRole("button", { name: "Verify" }));

		expect(await screen.findByLabelText("Password")).toBeInTheDocument();
		expect(screen.getByRole("alert")).toHaveTextContent("Garmin rejected the code. Log in again.");
		expect(screen.queryByLabelText("MFA code")).not.toBeInTheDocument();
	});

	it.each([
		["invalid-credentials", 422, "Garmin rejected the password."],
		["rate-limited", 429, "Garmin is limiting logins right now; wait before trying again."],
		["blocked", 502, "Garmin is limiting logins right now; wait before trying again."],
		["outage", 502, "Garmin is down; try again later."],
		["not-configured", 409, "Garmin is not configured: no e-mail is set."],
		["rejected", 502, "Garmin refused the token exchange."],
		["unexpected", 502, "Garmin answered in a way this app does not understand."],
	])("stays on the password step with a fixed sentence for %s", async (kind, status, sentence) => {
		vi.spyOn(globalThis, "fetch").mockImplementation(answerByPath({ "auth/garmin/login": () => problem(status, `urn:autonomics:problem:garmin-${kind}`, "Server title.") }));
		mount();

		await logIn(userEvent.setup());

		expect(await screen.findByRole("alert")).toHaveTextContent(sentence);
		expect(screen.getByLabelText("Password")).toHaveValue("");
	});

	it("describes any other failure by its title", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(answerByPath({ "auth/garmin/login": () => problem(503, "about:blank", "No database is configured.") }));
		mount();

		await logIn(userEvent.setup());

		expect(await screen.findByRole("alert")).toHaveTextContent("No database is configured.");
	});

	it("sends no request when the countdown reaches zero, and asks to log in again", async () => {
		// Testing Library drains its async wrapper with a real-looking setTimeout, so the fake clock also follows the real one.
		vi.useFakeTimers({ shouldAdvanceTime: true });
		vi.setSystemTime(new Date("2026-12-10T08:00:00Z"));
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(answerByPath({ "auth/garmin/login": () => json({ status: "mfaPending", challengeId: CHALLENGE, challengeExpiresAt: "2026-12-10T08:00:05Z" }) }));
		mount();
		const user = userEvent.setup({ advanceTimers: vi.advanceTimersByTime });

		await logIn(user);
		await act(async () => {
			await vi.advanceTimersByTimeAsync(0);
		});
		expect(screen.getByText("Code expires in 0:05")).toBeInTheDocument();
		await act(async () => {
			await vi.advanceTimersByTimeAsync(2000);
		});
		expect(screen.getByText("Code expires in 0:03")).toBeInTheDocument();
		await act(async () => {
			await vi.advanceTimersByTimeAsync(3000);
		});

		expect(screen.getByLabelText("Password")).toBeInTheDocument();
		expect(screen.getByRole("alert")).toHaveTextContent("The MFA code expired. Log in again.");
		expect(fetchMock.mock.calls.map((call) => call[0])).toEqual([LOGIN]);
	});

	it("holds the countdown while the code is verified, and ends connected with no error", async () => {
		// Testing Library drains its async wrapper with a real-looking setTimeout, so the fake clock also follows the real one.
		vi.useFakeTimers({ shouldAdvanceTime: true });
		vi.setSystemTime(new Date("2026-12-10T08:00:00Z"));
		let answerVerify: (response: Response) => void = () => undefined;
		const verified = new Promise<Response>((resolve) => {
			answerVerify = resolve;
		});
		const answer = answerByPath({ "auth/garmin/login": () => json({ status: "mfaPending", challengeId: CHALLENGE, challengeExpiresAt: "2026-12-10T08:00:05Z" }) });
		vi.spyOn(globalThis, "fetch").mockImplementation((input) => (String(input) === MFA ? verified : answer(input)));
		mount();
		const user = userEvent.setup({ advanceTimers: vi.advanceTimersByTime });

		await logIn(user);
		await act(async () => {
			await vi.advanceTimersByTimeAsync(0);
		});
		expect(screen.getByText("Code expires in 0:05")).toBeInTheDocument();
		await user.type(screen.getByLabelText("MFA code"), "123456");
		await user.click(screen.getByRole("button", { name: "Verify" }));
		await act(async () => {
			await vi.advanceTimersByTimeAsync(10_000);
		});

		expect(screen.getByRole("button", { name: "Verifying…" })).toBeInTheDocument();
		expect(screen.queryByRole("alert")).not.toBeInTheDocument();

		await act(async () => {
			answerVerify(json({ status: "connected", challengeId: null, challengeExpiresAt: null }));
			await vi.advanceTimersByTimeAsync(0);
		});

		expect(await screen.findByText("Connected to Garmin.")).toBeInTheDocument();
		expect(screen.queryByRole("alert")).not.toBeInTheDocument();
	});

	it("keeps the password and the challenge out of storage, query keys and the mutation cache", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(
			answerByPath({
				"auth/garmin/login": () => json({ status: "mfaPending", challengeId: CHALLENGE, challengeExpiresAt: new Date(Date.now() + 300_000).toISOString() }),
				"auth/garmin/mfa": () => json({ status: "connected", challengeId: null, challengeExpiresAt: null }),
			}),
		);
		const { client } = mount();
		const user = userEvent.setup();

		await logIn(user);
		await user.type(await screen.findByLabelText("MFA code"), "654321");
		await user.click(screen.getByRole("button", { name: "Verify" }));
		await screen.findByText("Connected to Garmin.");

		expect(postedTo(fetchMock, LOGIN)).toEqual([{ password: PASSWORD }]);
		const stored = Array.from({ length: localStorage.length }, (_, index) => `${localStorage.key(index)}=${localStorage.getItem(localStorage.key(index) ?? "")}`).join("\n");
		const keys = JSON.stringify(
			client
				.getQueryCache()
				.getAll()
				.map((query) => query.queryKey),
		);
		for (const secret of [PASSWORD, CHALLENGE, "654321"]) {
			expect(stored).not.toContain(secret);
			expect(keys).not.toContain(secret);
		}

		expect(client.getMutationCache().getAll()).toHaveLength(0);
		expect(sessionStorage.length).toBe(0);
	});

	it("closes from the connected step", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(answerByPath({ "auth/garmin/login": () => json({ status: "connected", challengeId: null, challengeExpiresAt: null }) }));
		const { onOpenChange } = mount();
		const user = userEvent.setup();

		await logIn(user);
		await user.click(await screen.findByRole("button", { name: "Close" }));

		expect(onOpenChange).toHaveBeenCalledWith(false);
	});
});
