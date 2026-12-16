import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Routes, Route, useNavigate } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { QueryClientProvider } from "@tanstack/react-query";
import { createQueryClient } from "../api/queries";
import { TimeZoneContext } from "../dateRange/timeZone";
import { TEST_TIME_ZONE } from "../test/timeZone";
import { renderWithProviders } from "../test/renderWithProviders";
import { ThrottleStrip } from "./ThrottleStrip";
import { greenDay, redDay, throttleSettings } from "./testFixtures";

/** The same providers as `renderWithProviders`, plus a navigate button so one mounted instance can change its URL range. */
function renderWithNavigate(url: string) {
	function Controls() {
		const navigate = useNavigate();
		return (
			<>
				<button type="button" onClick={() => navigate("/?from=2026-10-01&to=2026-10-16")}>
					Widen to October
				</button>
				<button type="button" onClick={() => navigate("/?from=2026-10-16&to=2026-12-09")}>
					Shift past the selection
				</button>
			</>
		);
	}

	return render(
		<QueryClientProvider client={createQueryClient(false)}>
			<TimeZoneContext.Provider value={TEST_TIME_ZONE}>
				<MemoryRouter initialEntries={[url]}>
					<Controls />
					<Routes>
						<Route path="/" element={<ThrottleStrip />} />
					</Routes>
				</MemoryRouter>
			</TimeZoneContext.Provider>
		</QueryClientProvider>,
	);
}

/** The 503 the failure cases answer with. */
const unavailable = () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 });
/** The tags GET that answers one stored travel day. */
const travelTags = () => new Response(JSON.stringify([{ date: "2026-10-15", tags: ["travel"] }]));

/** The strip's fetch mock: settings and history answer fixed; `dayTags` answers the tags GET, `put` the tags PUT. Both are factories, so a deferred save stays controllable and every read gets a fresh body. */
function mockStrip({ dayTags = () => new Response("[]"), put = () => new Response(JSON.stringify({ date: "2026-10-15", tags: [] })) }: { dayTags?: () => Response; put?: () => Response | Promise<Response> } = {}) {
	vi.spyOn(globalThis, "fetch").mockImplementation(async (input, init) => {
		const url = String(input);
		if (url.includes("/api/settings")) {
			return new Response(JSON.stringify({ throttle: throttleSettings }));
		}
		if (init?.method === "PUT") {
			return put();
		}
		if (url.includes("/api/day-tags")) {
			return dayTags();
		}
		return new Response(JSON.stringify([greenDay, redDay]));
	});
}

describe("ThrottleStrip", () => {
	beforeEach(() => {
		vi.useFakeTimers({ toFake: ["Date"] });
		vi.setSystemTime(new Date("2026-12-09T20:00:00Z"));
	});
	afterEach(() => {
		vi.restoreAllMocks();
		vi.useRealTimers();
	});

	it("asks for the selected range", async () => {
		mockStrip();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		expect(await screen.findByText("2 days: 1 Green, 1 Red, 0 Unknown")).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual(["/autonomics/api/throttle/history?from=2026-11-10&to=2026-12-09", "/autonomics/api/settings", "/autonomics/api/day-tags?from=2026-11-10&to=2026-12-09"]);
	});

	it("follows a custom range", async () => {
		mockStrip();
		renderWithProviders(<ThrottleStrip />, "/?from=2026-10-01&to=2026-10-20");

		expect(await screen.findByText("2 days: 1 Green, 1 Red, 0 Unknown")).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual(["/autonomics/api/throttle/history?from=2026-10-01&to=2026-10-20", "/autonomics/api/settings", "/autonomics/api/day-tags?from=2026-10-01&to=2026-10-20"]);
	});

	it("previews the tapped day and goes back to today", async () => {
		mockStrip();
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));

		expect(await screen.findByText("Viewing Thu, Oct 15")).toBeInTheDocument();
		expect(screen.getByRole("heading", { name: "Condition Green" })).toBeInTheDocument();
		expect(screen.getByText(/60d base 50\.1/)).toBeInTheDocument();

		const back = screen.getByRole("button", { name: "Back to today" });
		expect(back).not.toHaveClass("text-brand");
		expect(back).toHaveClass("text-muted");
		await user.click(back);
		expect(screen.queryByText("Viewing Thu, Oct 15")).not.toBeInTheDocument();
		expect(screen.queryByRole("heading", { name: "Condition Green" })).not.toBeInTheDocument();
	});

	it("drops the preview when the selection leaves the loaded range", async () => {
		mockStrip();
		// The range-aware override: only the fixture days inside the requested `from`/`to` come back.
		vi.mocked(fetch).mockImplementation(async (input) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}

			const query = new URL(url, "http://localhost").searchParams;
			const from = query.get("from") ?? "";
			const to = query.get("to") ?? "";
			return new Response(JSON.stringify([greenDay, redDay].filter((day) => day.date >= from && day.date <= to)));
		});
		const user = userEvent.setup();
		renderWithNavigate("/?from=2026-10-01&to=2026-10-16");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		expect(await screen.findByText("Viewing Thu, Oct 15")).toBeInTheDocument();

		// The same mounted instance moves to a range that excludes 2026-10-15, so `selectedDate` survives the change.
		await user.click(screen.getByRole("button", { name: "Shift past the selection" }));

		expect(await screen.findByText("1 days: 0 Green, 1 Red, 0 Unknown")).toBeInTheDocument();
		expect(screen.queryByText("Viewing Thu, Oct 15")).not.toBeInTheDocument();
		expect(screen.queryByRole("heading", { name: "Condition Green" })).not.toBeInTheDocument();
	});

	it("says why the history is unavailable", async () => {
		mockStrip();
		// Every answer fails: the strip says so and renders nothing else.
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }));

		renderWithProviders(<ThrottleStrip />);

		expect(await screen.findByText("Throttle history unavailable: No database is configured.")).toBeInTheDocument();
	});

	it("tags the previewed day in enum order and reloads the day tags", async () => {
		mockStrip({ dayTags: travelTags });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		expect(await screen.findByRole("button", { name: "Travel" })).toHaveAttribute("aria-pressed", "true");

		await user.click(screen.getByRole("button", { name: "Illness" }));

		const puts = vi.mocked(fetch).mock.calls.filter(([, init]) => init?.method === "PUT");
		expect(puts).toHaveLength(1);
		expect(String(puts[0][0])).toBe("/autonomics/api/day-tags/2026-10-15");
		expect(JSON.parse(puts[0][1]?.body as string)).toEqual({ tags: ["illness", "travel"] });
		await waitFor(() => expect(vi.mocked(fetch).mock.calls.filter(([input, init]) => String(input).includes("/api/day-tags") && init?.method === undefined)).toHaveLength(2));
	});

	it("reloads the throttle history after a tag write", async () => {
		mockStrip({ dayTags: travelTags });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		expect(await screen.findByRole("button", { name: "Travel" })).toHaveAttribute("aria-pressed", "true");

		await user.click(screen.getByRole("button", { name: "Illness" }));

		const puts = vi.mocked(fetch).mock.calls.filter(([, init]) => init?.method === "PUT");
		expect(puts).toHaveLength(1);
		expect(String(puts[0][0])).toBe("/autonomics/api/day-tags/2026-10-15");
		expect(JSON.parse(puts[0][1]?.body as string)).toEqual({ tags: ["illness", "travel"] });
		await waitFor(() => expect(vi.mocked(fetch).mock.calls.filter(([input, init]) => String(input).includes("/api/throttle/history") && init?.method === undefined)).toHaveLength(2));
	});

	it("says why a tag was not saved", async () => {
		mockStrip({ put: unavailable });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		await user.click(await screen.findByRole("button", { name: "Illness" }));

		expect(await screen.findByText("Tag not saved: No database is configured.")).toBeInTheDocument();
	});

	it("draws the read day tags on the strip's Tags row", async () => {
		mockStrip({ dayTags: travelTags });
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		expect(await screen.findByTitle("Thu, Oct 15: Travel")).toHaveClass("bg-muted");
	});

	it("says the tags are unavailable and marks the chips aria-disabled when the read fails", async () => {
		mockStrip({ dayTags: unavailable });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));

		expect(await screen.findByText("Tags unavailable: No database is configured.")).toBeInTheDocument();
		for (const chip of within(screen.getByRole("group", { name: "Tags for Thu, Oct 15" })).getAllByRole("button")) {
			expect(chip).toHaveAttribute("aria-disabled", "true");
			expect(chip).toHaveClass("opacity-60");
		}
	});

	it("hides a failed tag save's error on another day and shows it again when the saved-for day is selected", async () => {
		mockStrip({ put: unavailable });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		await user.click(await screen.findByRole("button", { name: "Illness" }));
		expect(await screen.findByText("Tag not saved: No database is configured.")).toBeInTheDocument();

		await user.click(screen.getByRole("button", { name: "Fri, Oct 16: Red; HRV fired" }));
		expect(await screen.findByRole("group", { name: "Tags for Fri, Oct 16" })).toBeInTheDocument();
		expect(screen.queryByRole("alert")).not.toBeInTheDocument();

		// M6.54 replaces M4.52's decision: returning to the day of the failure shows the error again.
		await user.click(screen.getByRole("button", { name: "Thu, Oct 15: Green" }));
		expect(await screen.findByRole("group", { name: "Tags for Thu, Oct 15" })).toBeInTheDocument();
		expect(screen.getByText("Tag not saved: No database is configured.")).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Illness" })).toBeEnabled();
	});

	it("clears a failed tag save's error after Back to today", async () => {
		mockStrip({ put: unavailable });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		await user.click(await screen.findByRole("button", { name: "Illness" }));
		expect(await screen.findByText("Tag not saved: No database is configured.")).toBeInTheDocument();

		await user.click(screen.getByRole("button", { name: "Back to today" }));
		expect(screen.queryByRole("alert")).not.toBeInTheDocument();
		// M6.54 replaces M4.52's decision: re-selecting the saved-for day shows the error again.
		await user.click(screen.getByRole("button", { name: "Thu, Oct 15: Green" }));
		expect(await screen.findByRole("group", { name: "Tags for Thu, Oct 15" })).toBeInTheDocument();
		expect(screen.getByText("Tag not saved: No database is configured.")).toBeInTheDocument();
	});

	it("keeps the chip focused while its save runs, and a second click fires no second PUT", async () => {
		// The deferred PUT: the test resolves it at the end.
		let releasePut: ((response: Response) => void) | undefined;
		const putResult = new Promise<Response>((resolve) => {
			releasePut = resolve;
		});
		mockStrip({ put: () => putResult });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		const illness = await screen.findByRole("button", { name: "Illness" });
		await user.click(illness);

		// The chip keeps focus while its save runs — a `disabled` button is not focusable, an `aria-disabled` one is.
		expect(illness).toHaveAttribute("aria-disabled", "true");
		expect(illness).not.toBeDisabled();
		illness.focus();
		expect(document.activeElement).toBe(illness);
		await user.click(illness);
		expect(vi.mocked(fetch).mock.calls.filter(([, init]) => init?.method === "PUT")).toHaveLength(1);

		releasePut?.(new Response(JSON.stringify({ date: "2026-10-15", tags: ["illness"] })));
		await waitFor(() => expect(vi.mocked(fetch).mock.calls.filter(([input, init]) => String(input).includes("/api/day-tags") && init?.method === undefined)).toHaveLength(2));
	});

	it("shows a tag-save error only under the day its PUT was made for, also when the save fails after a switch", async () => {
		// The deferred PUT: the test rejects it after switching to another day.
		let rejectPut: ((error: Error) => void) | undefined;
		const putFailure = new Promise<Response>((_, reject) => {
			rejectPut = reject;
		});
		mockStrip({ put: () => putFailure });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		await user.click(await screen.findByRole("button", { name: "Illness" }));
		await waitFor(() => expect(rejectPut).toBeDefined());

		// The switch happens while the PUT is in flight; the save then fails under the new day.
		await user.click(screen.getByRole("button", { name: "Fri, Oct 16: Red; HRV fired" }));
		rejectPut?.(new Error("No database is configured."));

		await screen.findByRole("group", { name: "Tags for Fri, Oct 16" });
		expect(screen.queryByText("Tag not saved: No database is configured.")).not.toBeInTheDocument();

		// Returning to the day the PUT was made for shows the error there.
		await user.click(screen.getByRole("button", { name: "Thu, Oct 15: Green" }));
		expect(await screen.findByText("Tag not saved: No database is configured.")).toBeInTheDocument();
	});

	it("gives the strip's day row one Tab stop, moves the selection with the arrow keys, and rings the selected day", async () => {
		mockStrip();
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		const firstDay = await screen.findByRole("button", { name: "Thu, Oct 15: Green" });
		const secondDay = screen.getByRole("button", { name: "Fri, Oct 16: Red; HRV fired" });
		// One Tab stop in the row: the first day's cell until a day is selected.
		expect(firstDay).toHaveAttribute("tabindex", "0");
		expect(secondDay).toHaveAttribute("tabindex", "-1");

		firstDay.focus();
		await user.keyboard("{ArrowRight}");
		expect(secondDay).toHaveAttribute("aria-pressed", "true");
		expect(document.activeElement).toBe(secondDay);
		expect(secondDay).toHaveClass("ring-2", "ring-inset", "ring-brand");
		expect(firstDay).not.toHaveClass("ring-brand");
		// The ring renders in the other rows' cells for the selected day too.
		expect(screen.getByTitle("Thu, Oct 15, HRV: Clear")).not.toHaveClass("ring-brand");
		expect(screen.getByTitle("Fri, Oct 16, HRV: Fired")).toHaveClass("ring-brand");

		await user.keyboard("{Home}");
		expect(firstDay).toHaveAttribute("aria-pressed", "true");
		await user.keyboard("{End}");
		expect(secondDay).toHaveAttribute("aria-pressed", "true");

		// Clicking the selected day still toggles the selection off.
		await user.click(secondDay);
		expect(secondDay).toHaveAttribute("aria-pressed", "false");
		expect(secondDay).not.toHaveClass("ring-brand");
	});

	it("keeps the chips disabled on another day while a tag save runs", async () => {
		// passes-at-base: a running save keeps every chip disabled on every day until it ends.
		mockStrip({ put: () => new Promise<Response>(() => undefined) });
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		await user.click(await screen.findByRole("button", { name: "Illness" }));
		await waitFor(() => expect(screen.getByRole("button", { name: "Illness" })).toHaveAttribute("aria-disabled", "true"));

		await user.click(screen.getByRole("button", { name: "Fri, Oct 16: Red; HRV fired" }));
		const chips = within(await screen.findByRole("group", { name: "Tags for Fri, Oct 16" })).getAllByRole("button");
		expect(chips).toHaveLength(6);
		for (const chip of chips) {
			expect(chip).toHaveAttribute("aria-disabled", "true");
		}
	});
});
