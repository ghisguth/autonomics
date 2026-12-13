import { act, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { comparisons } from "../runs/testFixtures";
import { strength } from "../strength/testFixtures";
import { emptyDay, wellnessResponse } from "../wellness/testFixtures";
import { SNAPSHOT_METRICS } from "./snapshot";
import { TrainingSnapshot } from "./TrainingSnapshot";

const requested = () => vi.mocked(fetch).mock.calls.map((call) => decodeURIComponent(String(call[0])));

describe("TrainingSnapshot", () => {
	beforeEach(() => {
		vi.useFakeTimers({ toFake: ["Date"] });
		vi.setSystemTime(new Date("2026-12-09T20:00:00Z"));
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => {
			const path = String(input).split("?")[0];
			const bodies: Record<string, unknown> = {
				"/autonomics/api/wellness": wellnessResponse([...SNAPSHOT_METRICS]),
				"/autonomics/api/runs/comparisons": comparisons,
				"/autonomics/api/strength": strength,
			};
			return new Response(JSON.stringify(bodies[path] ?? []));
		});
	});
	afterEach(() => {
		vi.restoreAllMocks();
		vi.useRealTimers();
	});

	it("reads 90 wellness days and the activities of the range, every window ending on the range end", async () => {
		renderWithProviders(<TrainingSnapshot />, "/?range=30d");

		expect(await screen.findByText("51.4")).toBeInTheDocument();
		expect(requested().sort()).toEqual(
			[`/autonomics/api/wellness?from=2026-09-11&to=2026-12-09&metrics=${SNAPSHOT_METRICS.join(",")}`, "/autonomics/api/runs/comparisons?from=2026-11-10&to=2026-12-09", "/autonomics/api/strength?from=2026-11-10&to=2026-12-09"].sort(),
		);
	});

	it("reads the week before a range shorter than a week, so the last 7 days are whole", async () => {
		renderWithProviders(<TrainingSnapshot />, "/?from=2026-10-01&to=2026-10-02");

		await screen.findByText("51.4");
		expect(requested()).toContain("/autonomics/api/runs/comparisons?from=2026-09-26&to=2026-10-02");
		expect(requested()).toContain("/autonomics/api/wellness?from=2026-07-05&to=2026-10-02&metrics=" + SNAPSHOT_METRICS.join(","));
	});

	it("rolls the range window over at midnight in an open tab", async () => {
		renderWithProviders(<TrainingSnapshot />, "/?range=30d");
		await screen.findByText("51.4");
		expect(requested()).toContain(`/autonomics/api/wellness?from=2026-09-11&to=2026-12-09&metrics=${SNAPSHOT_METRICS.join(",")}`);

		vi.setSystemTime(new Date("2026-12-10T08:30:00Z"));
		act(() => {
			document.dispatchEvent(new Event("visibilitychange"));
		});

		await vi.waitFor(() => expect(requested()).toContain(`/autonomics/api/wellness?from=2026-09-12&to=2026-12-10&metrics=${SNAPSHOT_METRICS.join(",")}`));
	});

	it("carries the range on its links", async () => {
		renderWithProviders(<TrainingSnapshot />, "/?range=30d");

		const link = await screen.findByRole("link", { name: "Acute load" });
		expect(link).toHaveAttribute("href", "/wellness?range=30d&family=load");
	});

	it("leaves the wellness tiles standing when the runs read fails, and says why in the last 7 days", async () => {
		const answer = vi.mocked(fetch).getMockImplementation()!;
		vi.mocked(fetch).mockImplementation(async (input, init) => (String(input).startsWith("/autonomics/api/runs") ? new Response(JSON.stringify({ title: "Runs are down." }), { status: 503 }) : answer(input, init)));

		renderWithProviders(<TrainingSnapshot />, "/?range=30d");

		const week = (await screen.findByRole("heading", { level: 3, name: "Last 7 days" })).parentElement as HTMLElement;
		expect(await within(week).findByRole("alert")).toHaveTextContent("Runs are down.");
		expect(screen.getByText("51.4")).toBeInTheDocument();
	});

	it("shows an empty tile for a range without wellness rows", async () => {
		const answer = vi.mocked(fetch).getMockImplementation()!;
		vi.mocked(fetch).mockImplementation(async (input, init) =>
			String(input).startsWith("/autonomics/api/wellness") ? new Response(JSON.stringify({ ...wellnessResponse([]), days: [emptyDay("2026-12-09")], vo2Trend: null })) : answer(input, init),
		);

		renderWithProviders(<TrainingSnapshot />, "/?range=30d");

		expect(await screen.findByText("No VO2 max in the last 90 days")).toBeInTheDocument();
	});
});
