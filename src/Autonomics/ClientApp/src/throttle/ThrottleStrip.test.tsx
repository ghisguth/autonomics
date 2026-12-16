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

describe("ThrottleStrip", () => {
	beforeEach(() => {
		vi.useFakeTimers({ toFake: ["Date"] });
		vi.setSystemTime(new Date("2026-12-09T20:00:00Z"));
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (url.includes("/api/day-tags")) {
				return new Response("[]");
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
	});
	afterEach(() => {
		vi.restoreAllMocks();
		vi.useRealTimers();
	});

	it("asks for the selected range", async () => {
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		expect(await screen.findByText("2 days: 1 Green, 1 Red, 0 Unknown")).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual(["/autonomics/api/throttle/history?from=2026-11-10&to=2026-12-09", "/autonomics/api/settings", "/autonomics/api/day-tags?from=2026-11-10&to=2026-12-09"]);
	});

	it("follows a custom range", async () => {
		renderWithProviders(<ThrottleStrip />, "/?from=2026-10-01&to=2026-10-20");

		expect(await screen.findByText("2 days: 1 Green, 1 Red, 0 Unknown")).toBeInTheDocument();
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual(["/autonomics/api/throttle/history?from=2026-10-01&to=2026-10-20", "/autonomics/api/settings", "/autonomics/api/day-tags?from=2026-10-01&to=2026-10-20"]);
	});

	it("previews the tapped day and goes back to today", async () => {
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
		// The range-aware mock: only the fixture days inside the requested `from`/`to` come back.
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
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }));

		renderWithProviders(<ThrottleStrip />);

		expect(await screen.findByText("Throttle history unavailable: No database is configured.")).toBeInTheDocument();
	});

	it("tags the previewed day in enum order and reloads the day tags", async () => {
		// The day-tags-aware mock: the GET answers the stored tags, the PUT answers the stored set.
		vi.mocked(fetch).mockImplementation(async (input, init) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (init?.method === "PUT") {
				return new Response(JSON.stringify({ date: "2026-10-15", tags: ["illness", "travel"] }));
			}
			if (url.includes("/api/day-tags")) {
				return new Response(JSON.stringify([{ date: "2026-10-15", tags: ["travel"] }]));
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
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
		// The day-tags-aware mock: the GET answers the stored tags, the PUT answers the stored set.
		vi.mocked(fetch).mockImplementation(async (input, init) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (init?.method === "PUT") {
				return new Response(JSON.stringify({ date: "2026-10-15", tags: ["illness", "travel"] }));
			}
			if (url.includes("/api/day-tags")) {
				return new Response(JSON.stringify([{ date: "2026-10-15", tags: ["travel"] }]));
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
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
		vi.mocked(fetch).mockImplementation(async (input, init) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (init?.method === "PUT") {
				return new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 });
			}
			if (url.includes("/api/day-tags")) {
				return new Response("[]");
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		await user.click(await screen.findByRole("button", { name: "Illness" }));

		expect(await screen.findByText("Tag not saved: No database is configured.")).toBeInTheDocument();
	});

	it("draws the read day tags on the strip's Tags row", async () => {
		vi.mocked(fetch).mockImplementation(async (input) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (url.includes("/api/day-tags")) {
				return new Response(JSON.stringify([{ date: "2026-10-15", tags: ["travel"] }]));
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		expect(await screen.findByTitle("Thu, Oct 15: Travel")).toHaveClass("bg-muted");
	});

	it("says the tags are unavailable and disables the chips when the read fails", async () => {
		vi.mocked(fetch).mockImplementation(async (input) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (url.includes("/api/day-tags")) {
				return new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 });
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));

		expect(await screen.findByText("Tags unavailable: No database is configured.")).toBeInTheDocument();
		for (const chip of within(screen.getByRole("group", { name: "Tags for Thu, Oct 15" })).getAllByRole("button")) {
			expect(chip).toBeDisabled();
		}
	});

	it("hides a failed tag save's error on another day and shows it again when the saved-for day is selected", async () => {
		vi.mocked(fetch).mockImplementation(async (input, init) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (init?.method === "PUT") {
				return new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 });
			}
			if (url.includes("/api/day-tags")) {
				return new Response("[]");
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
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
		vi.mocked(fetch).mockImplementation(async (input, init) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (init?.method === "PUT") {
				return new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 });
			}
			if (url.includes("/api/day-tags")) {
				return new Response("[]");
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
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

	it("shows a tag-save error only under the day its PUT was made for, also when the save fails after a switch", async () => {
		// The deferred PUT: the test rejects it after switching to another day.
		let rejectPut: ((error: Error) => void) | undefined;
		vi.mocked(fetch).mockImplementation(async (input, init) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (init?.method === "PUT") {
				return new Promise<Response>((_, reject) => {
					rejectPut = reject;
				});
			}
			if (url.includes("/api/day-tags")) {
				return new Response("[]");
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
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

	it("keeps the chips disabled on another day while a tag save runs", async () => {
		// passes-at-base: a running save keeps every chip disabled on every day until it ends.
		vi.mocked(fetch).mockImplementation(async (input, init) => {
			const url = String(input);
			if (url.includes("/api/settings")) {
				return new Response(JSON.stringify({ throttle: throttleSettings }));
			}
			if (init?.method === "PUT") {
				return new Promise<Response>(() => undefined);
			}
			if (url.includes("/api/day-tags")) {
				return new Response("[]");
			}
			return new Response(JSON.stringify([greenDay, redDay]));
		});
		const user = userEvent.setup();
		renderWithProviders(<ThrottleStrip />, "/?range=30d");

		await user.click(await screen.findByRole("button", { name: "Thu, Oct 15: Green" }));
		await user.click(await screen.findByRole("button", { name: "Illness" }));
		await waitFor(() => expect(screen.getByRole("button", { name: "Illness" })).toBeDisabled());

		await user.click(screen.getByRole("button", { name: "Fri, Oct 16: Red; HRV fired" }));
		const chips = within(await screen.findByRole("group", { name: "Tags for Fri, Oct 16" })).getAllByRole("button");
		expect(chips).toHaveLength(6);
		for (const chip of chips) {
			expect(chip).toBeDisabled();
		}
	});
});
