import { screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useLocation } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { emptyDay, wellnessResponse } from "./testFixtures";
import { WellnessPage } from "./WellnessPage";

const range = "from=2026-11-10&to=2026-11-12";

function Probe() {
	const location = useLocation();
	return <output aria-label="location">{location.search}</output>;
}

function page(url: string) {
	return renderWithProviders(
		<>
			<WellnessPage />
			<Probe />
		</>,
		url,
	);
}

function requested(): URL[] {
	return vi.mocked(fetch).mock.calls.map((call) => new URL(String(call[0]), "http://localhost"));
}

describe("WellnessPage", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => new Response(JSON.stringify(String(input).includes("/api/day-tags") ? [] : wellnessResponse([]))));
	});
	afterEach(() => {
		vi.useRealTimers();
		vi.restoreAllMocks();
	});

	it("requests only the keys of the VO2 family by default", async () => {
		page(`/wellness?${range}`);

		expect(await screen.findByRole("button", { name: "VO2 and ACWR" })).toHaveAttribute("aria-pressed", "true");
		const [url] = requested();
		expect(url.pathname).toBe("/autonomics/api/wellness");
		expect(url.searchParams.get("from")).toBe("2026-11-10");
		expect(url.searchParams.get("metrics")).toBe("vo2Max,fitnessAge,acwr,trainingStatus,fitnessTrend");
	});

	it("sets family in the URL on a tab click, keeps the range and requests that family", async () => {
		page(`/wellness?${range}`);
		await userEvent.setup().click(await screen.findByRole("button", { name: "Sleep" }));

		expect(await screen.findByRole("heading", { level: 3, name: "Sleep duration" })).toBeInTheDocument();
		expect(screen.getByLabelText("location")).toHaveTextContent(`${range}&family=sleep`);
		expect(
			requested()
				.filter((url) => url.pathname.endsWith("/wellness"))
				.at(-1)
				?.searchParams.get("metrics"),
		).toBe("sleepScore,sleepS,sleepDeepPercent,sleepRemPercent,sleepStressAvg");
	});

	it("shows VO2 for an unknown family", async () => {
		page(`/wellness?${range}&family=nope`);

		expect(await screen.findByRole("button", { name: "VO2 and ACWR" })).toHaveAttribute("aria-pressed", "true");
	});

	it("shows the problem title when the API answers 400", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "One or more validation errors occurred.", status: 400 }), { status: 400 }));

		page(`/wellness?${range}`);

		expect(await screen.findByRole("alert")).toHaveTextContent("Wellness unavailable: One or more validation errors occurred.");
	});

	it("keeps the family tabs mounted and focused while the next family loads", async () => {
		page(`/wellness?${range}`);
		const user = userEvent.setup();
		await screen.findByRole("heading", { level: 3, name: "VO2 max" });
		const releases: ((response: Response) => void)[] = [];
		vi.mocked(fetch).mockImplementation(() => new Promise<Response>((resolve) => releases.push(resolve)));

		const sleep = screen.getByRole("button", { name: "Sleep" });
		await user.click(sleep);

		expect(await screen.findByText("Loading the wellness data…")).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Sleep" })).toBe(sleep);
		expect(sleep).toHaveFocus();
		expect(sleep).toHaveAttribute("aria-pressed", "true");

		for (const release of releases) {
			release(new Response(JSON.stringify(wellnessResponse([]))));
		}
		expect(await screen.findByRole("heading", { level: 3, name: "Sleep duration" })).toBeInTheDocument();
		expect(screen.getByRole("button", { name: "Sleep" })).toBe(sleep);
	});

	it("keeps the family tabs when a family fails, so another can be chosen", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "Boom.", status: 500 }), { status: 500 }));
		page(`/wellness?${range}`);

		expect(await screen.findByRole("alert")).toHaveTextContent("Wellness unavailable: Boom.");
		expect(screen.getByRole("button", { name: "Sleep" })).toBeInTheDocument();
	});

	it("asks for the settings only on the sleep family and draws the short sleep line from them", async () => {
		vi.mocked(fetch).mockImplementation(async (input) => {
			const url = String(input);
			if (url.includes("/api/day-tags")) {
				return new Response("[]");
			}

			return new Response(JSON.stringify(url.includes("/api/settings") ? { throttle: { shortSleepHours: 6 } } : wellnessResponse([])));
		});
		page(`/wellness?${range}`);
		await screen.findByRole("heading", { level: 3, name: "VO2 max" });
		expect(requested().some((url) => url.pathname.endsWith("/settings"))).toBe(false);

		await userEvent.setup().click(screen.getByRole("button", { name: "Sleep" }));

		expect(await screen.findByText("Short sleep: 6.0 h")).toBeInTheDocument();
		expect(requested().filter((url) => url.pathname.endsWith("/settings"))).toHaveLength(1);
	});

	it("draws no short sleep line when the settings are not a number", async () => {
		page(`/wellness?${range}&family=sleep`);

		expect(await screen.findByRole("heading", { level: 3, name: "Sleep duration" })).toBeInTheDocument();
		expect(requested().some((url) => url.pathname.endsWith("/settings"))).toBe(true);
		expect(screen.queryByText(/^Short sleep:/)).not.toBeInTheDocument();
	});

	it("forwards today so the Vitals Max HR headline ends at the last complete day", async () => {
		vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-11-13T07:00:00Z") }); // 2026-11-12 23:00 in Los Angeles
		const days = [150, 160, 170].map((maxHrBpm, index) => ({ ...emptyDay(`2026-11-1${index}`), maxHrBpm }));
		vi.mocked(fetch).mockImplementation(async (input) => new Response(JSON.stringify(String(input).includes("/api/day-tags") ? [] : { ...wellnessResponse([]), days })));
		page(`/wellness?from=2026-11-10&to=2026-11-12&family=vitals`);

		const heading = await screen.findByRole("heading", { level: 3, name: "Maximum heart rate" });
		const figure = heading.closest("figure") as HTMLElement;
		expect(within(figure).getByText("Max HR 160 bpm · avg 155")).toBeInTheDocument();
		expect(
			requested()
				.filter((url) => url.pathname.endsWith("/wellness"))
				.at(-1)
				?.searchParams.get("metrics"),
		).not.toContain("maxHrPeak7");
	});

	it("reads the day tags of the range and draws them on the charts", async () => {
		vi.mocked(fetch).mockImplementation(async (input) => new Response(JSON.stringify(String(input).includes("/api/day-tags") ? [{ date: "2026-11-11", tags: ["travel"] }] : wellnessResponse([]))));
		page(`/wellness?${range}`);

		const list = await screen.findByRole("list", { name: "VO2 max markers" });
		expect(
			within(list)
				.getAllByRole("listitem")
				.map((item) => item.textContent),
		).toEqual(["Wed, Nov 11: Travel"]);
		const tagRequests = requested().filter((url) => url.pathname === "/autonomics/api/day-tags");
		expect(tagRequests).toHaveLength(1);
		expect(tagRequests[0].search).toBe("?from=2026-11-10&to=2026-11-12");
	});
});
