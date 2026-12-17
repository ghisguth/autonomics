import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useLocation } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { BodyPage } from "./BodyPage";
import { bodyGoal, readings } from "./testFixtures";

const range = "from=2026-11-10&to=2026-11-12";

function Probe() {
	return <output aria-label="location">{useLocation().search}</output>;
}

/** The requested body URLs, ignoring the settings request the scale tab makes for its targets. */
function bodyUrls(): string[] {
	return vi
		.mocked(fetch)
		.mock.calls.map((call) => String(call[0]))
		.filter((url) => url.includes("/api/body"));
}

function page(url: string) {
	return renderWithProviders(
		<>
			<BodyPage />
			<Probe />
		</>,
		url,
	);
}

describe("BodyPage", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
		vi.spyOn(globalThis, "fetch").mockImplementation(async (input) => new Response(JSON.stringify(String(input).includes("/api/body/goal") ? bodyGoal : readings)));
	});
	afterEach(() => vi.restoreAllMocks());

	it("fetches once for both tabs and sets family on a tab click, keeping the range", async () => {
		page(`/body?${range}`);
		await userEvent.setup().click(await screen.findByRole("button", { name: "Tape" }));

		expect(await screen.findByRole("table", { name: "Tape change" })).toBeInTheDocument();
		expect(screen.getByLabelText("location")).toHaveTextContent(`${range}&family=tape`);
		expect(bodyUrls()).toEqual([`/autonomics/api/body?${range}`, "/autonomics/api/body/goal?date=2026-11-12"]);
	});

	it("asks the goal endpoint with the range end on the scale tab and draws the card", async () => {
		page(`/body?${range}`);

		expect(await screen.findByRole("group", { name: "Goal" })).toBeInTheDocument();
		expect(screen.getByText("6.9 kg above the band ·")).toBeInTheDocument();
		expect(bodyUrls()).toContain("/autonomics/api/body/goal?date=2026-11-12");
	});

	it("says the goal is unavailable once when the goal read failed", async () => {
		vi.mocked(fetch).mockImplementation(async (input) => (String(input).includes("/api/body/goal") ? new Response("", { status: 500 }) : new Response(JSON.stringify(readings))));

		page(`/body?${range}`);

		const alerts = await screen.findAllByRole("alert");
		expect(alerts).toHaveLength(1);
		expect(alerts[0]).toHaveTextContent("Goal unavailable: HTTP 500");
	});

	// passes-at-base: pins that the tape tab never asks for the goal
	it("asks for no goal on the tape tab", async () => {
		page(`/body?${range}&family=tape`);

		expect(await screen.findByRole("table", { name: "Tape change" })).toBeInTheDocument();
		expect(
			vi
				.mocked(fetch)
				.mock.calls.map((call) => String(call[0]))
				.filter((url) => url.includes("/api/body/goal")),
		).toEqual([]);
	});

	// passes-at-base: pins that the tape tab never asks for the settings
	it("asks for no settings on the tape tab", async () => {
		page(`/body?${range}&family=tape`);

		expect(await screen.findByRole("table", { name: "Tape change" })).toBeInTheDocument();
		expect(
			vi
				.mocked(fetch)
				.mock.calls.map((call) => String(call[0]))
				.filter((url) => url.endsWith("/api/settings")),
		).toEqual([]);
	});

	it("asks for the settings on the scale tab and draws the targets from them", async () => {
		vi.mocked(fetch).mockImplementation(
			async (input) => new Response(JSON.stringify(String(input).includes("/api/settings") ? { targets: { weightMinKg: 80, weightMaxKg: 82, leanMassFloorKg: null } } : String(input).includes("/api/body/goal") ? bodyGoal : readings)),
		);

		page(`/body?${range}`);

		expect(await screen.findByText("Weight band: 80.0–82.0 kg")).toBeInTheDocument();
		expect(
			vi
				.mocked(fetch)
				.mock.calls.map((call) => String(call[0]))
				.filter((url) => url.endsWith("/api/settings")),
		).toHaveLength(1);
		expect(screen.queryByText(/^Lean mass floor:/)).not.toBeInTheDocument();
	});

	// passes-at-base: pins the existing fallback to the first family
	it("shows the scale family for an unknown family", async () => {
		page(`/body?${range}&family=nope`);

		expect(await screen.findByRole("button", { name: "Scale" })).toHaveAttribute("aria-pressed", "true");
	});

	it("shows the problem title when the API answers 400", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "Range too long.", status: 400 }), { status: 400 }));

		page(`/body?${range}`);

		expect(await screen.findByRole("alert")).toHaveTextContent("Body measurements unavailable: Range too long.");
	});

	describe("an empty range", () => {
		const empty = "from=2026-11-11&to=2026-12-10";

		/** The range stays empty; the last-reading endpoint answers with `last` (or fails with `status`). */
		function answer(last: { kind: string; date: string | null } | null, status = 200) {
			vi.mocked(fetch).mockImplementation(async (input) => (String(input).includes("/api/body/last") ? new Response(JSON.stringify(last), { status }) : new Response("[]")));
		}

		it("asks the last-reading endpoint when the range is empty, not the whole archive", async () => {
			answer({ kind: "scale", date: "2026-11-10" });

			page(`/body?${empty}`);

			expect(await screen.findByText("No readings in this range. Last reading Tue, Nov 10.")).toBeInTheDocument();
			expect(screen.getByRole("button", { name: "Upload FitIndex CSV" })).toBeInTheDocument();
			expect(bodyUrls()).toEqual([`/autonomics/api/body?${empty}`, "/autonomics/api/body/goal?date=2026-12-10", "/autonomics/api/body/last?kind=scale"]);
		});

		it("derives the Show it range from the date the endpoint answers", async () => {
			answer({ kind: "scale", date: "2026-10-20" });

			page(`/body?${empty}`);

			expect(await screen.findByText("No readings in this range. Last reading Tue, Oct 20.")).toBeInTheDocument();
			const showIt = screen.getByRole("link", { name: "Show it" });
			const target = new URLSearchParams(showIt.getAttribute("href")?.split("?")[1]);
			expect([target.get("from"), target.get("to")]).toEqual(["2026-09-21", "2026-10-20"]);
			expect(showIt).not.toHaveClass("text-brand");
			expect(showIt).toHaveClass("decoration-hairline-strong");
		});

		it("points an empty tape tab at the tape kind", async () => {
			answer({ kind: "tape", date: "2026-10-20" });

			page(`/body?${empty}&family=tape`);

			expect(await screen.findByText("No readings in this range. Last reading Tue, Oct 20.")).toBeInTheDocument();
			expect(bodyUrls()).toEqual([`/autonomics/api/body?${empty}`, "/autonomics/api/body/last?kind=tape"]);
		});

		it("says No readings yet when there is no reading at all", async () => {
			answer({ kind: "scale", date: null });

			page(`/body?${empty}`);

			expect(await screen.findByText("No readings yet. Upload a FitIndex CSV with the upload button, here or in the header.")).toBeInTheDocument();
			expect(screen.queryByRole("link", { name: "Show it" })).not.toBeInTheDocument();
			expect(screen.getByRole("button", { name: "Upload FitIndex CSV" })).toBeInTheDocument();
			expect(bodyUrls()).toEqual([`/autonomics/api/body?${empty}`, "/autonomics/api/body/goal?date=2026-12-10", "/autonomics/api/body/last?kind=scale"]);
		});

		it("shows the notice alone on an empty tape tab", async () => {
			answer({ kind: "tape", date: "2026-11-10" });

			const { container } = page(`/body?${empty}&family=tape`);

			expect(await screen.findByText("No readings in this range. Last reading Tue, Nov 10.")).toBeInTheDocument();
			expect(container.querySelectorAll("figure")).toHaveLength(0);
			expect(screen.queryByRole("table", { name: "Daily body measurements" })).not.toBeInTheDocument();
			expect(screen.queryByRole("checkbox", { name: "Last reading of the day" })).not.toBeInTheDocument();
		});

		it("says nothing about the past when the last-reading call fails", async () => {
			answer(null, 500);

			page(`/body?${empty}`);

			expect(await screen.findByText("No readings in this range.")).toBeInTheDocument();
			expect(screen.queryByRole("link", { name: "Show it" })).not.toBeInTheDocument();
			expect(screen.getByRole("button", { name: "Upload FitIndex CSV" })).toBeInTheDocument();
		});

		it("asks no last-reading request when the range has readings", async () => {
			page(`/body?${range}`);
			await screen.findByRole("heading", { level: 3, name: "Weight" });

			expect(bodyUrls()).toEqual([`/autonomics/api/body?${range}`, "/autonomics/api/body/goal?date=2026-11-12"]);
			expect(screen.queryByRole("button", { name: "Upload FitIndex CSV" })).not.toBeInTheDocument();
		});
	});
});
