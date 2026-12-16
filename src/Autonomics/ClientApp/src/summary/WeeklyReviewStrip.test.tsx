import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { WeeklyReviewDto } from "../api/types";
import { WeeklyReviewStrip } from "./WeeklyReviewStrip";
import { week } from "./testFixtures";

/** Five full weeks of invented values: the last is the latest complete week W, the four before it are the mean baseline. */
const fiveWeeks = [
	week("2026-10-05", { training: { totalLoad: 100, runDistanceKm: 10, runSessions: 2, strengthSessions: 1 }, wellness: { hrvLastNightMs: 40, sleepS: 252_000 }, body: { weightKg: 80 } }),
	week("2026-10-12", { training: { totalLoad: 200, runDistanceKm: 20, runSessions: 3, strengthSessions: 2 }, wellness: { hrvLastNightMs: 50, sleepS: 266_000 }, body: { weightKg: 81 } }),
	week("2026-10-19", { training: { totalLoad: 300, runDistanceKm: 30, runSessions: 4, strengthSessions: 3 }, wellness: { hrvLastNightMs: 60, sleepS: 280_000 }, body: { weightKg: 82 } }),
	week("2026-10-26", { training: { totalLoad: 350, runDistanceKm: 36, runSessions: 5, strengthSessions: 4 }, wellness: { hrvLastNightMs: 64, sleepS: 294_000 }, body: { weightKg: 83 } }),
	week("2026-11-02", { training: { totalLoad: 400, runDistanceKm: 40, runSessions: 6, strengthSessions: 5 }, wellness: { hrvLastNightMs: 70, sleepS: 308_000 }, body: { weightKg: 84 } }),
];

/** The API's review of fiveWeeks: W 2026-11-02, the four full weeks before it are the baseline. */
const fiveWeeksReview: WeeklyReviewDto = {
	weekStart: "2026-11-02",
	baselineWeeks: 4,
	metrics: [
		{ metric: "totalLoad", value: 400, change: 50, mean: 237.5 },
		{ metric: "runDistanceKm", value: 40, change: 4, mean: 24 },
		{ metric: "strengthSessions", value: 5, change: 1, mean: 2.5 },
		{ metric: "hrvLastNightMs", value: 70, change: 6, mean: 53.5 },
		{ metric: "sleepS", value: 44000, change: 2000, mean: 39000 },
		{ metric: "weightKg", value: 84, change: 1, mean: 81.5 },
	],
};

const strip = () => screen.getByRole("group", { name: "Weekly review" });
const tile = (name: string) => within(strip()).getByRole("group", { name }).textContent?.replace(/\s+/g, " ").trim();

describe("WeeklyReviewStrip", () => {
	// passes-at-base: the tiles render the same numbers the old browser derivation produced from the same weeks
	it("compares the latest complete week with the prior week and the 4-week mean", () => {
		render(<WeeklyReviewStrip weeks={fiveWeeks} review={fiveWeeksReview} />);

		expect(within(strip()).getByText("week of Nov 2")).toBeInTheDocument();
		expect(tile("Total load")).toBe("Total load400.0+50.04-week mean: 237.5");
		expect(tile("Run")).toBe("Run40.0 km+4.0 km4-week mean: 24.0 km");
		expect(tile("Strength")).toBe("Strength5+14-week mean: 2.5");
		expect(tile("HRV")).toBe("HRV70.0 ms+6.0 ms4-week mean: 53.5 ms");
		expect(tile("Sleep")).toBe("Sleep12h 13m+33m4-week mean: 10h 50m");
		expect(tile("Weight")).toBe("Weight84.0 kg+1.0 kg4-week mean: 81.5 kg");
	});

	it("shows the API's nightly sleep over the nights that have sleep, not over daysWithData", () => {
		// The week stores 252 000 s with seven days of data, but only five nights have sleep: the API
		// answers 50 400 s (14h 0m); the browser's old derivation divided by daysWithData (10h 0m).
		const sleepWeeks = [...fiveWeeks.slice(0, 4), { ...fiveWeeks[4], wellness: { ...fiveWeeks[4].wellness, sleepS: 252_000 } }];
		const review: WeeklyReviewDto = {
			...fiveWeeksReview,
			metrics: fiveWeeksReview.metrics.map((metric) => (metric.metric === "sleepS" ? { metric: "sleepS", value: 50_400, change: 8_400, mean: 39_000 } : metric)),
		};
		render(<WeeklyReviewStrip weeks={sleepWeeks} review={review} />);

		expect(tile("Sleep")).toBe("Sleep14h 00m+2h 20m4-week mean: 10h 50m");
	});

	it("labels the heading with a generated id, never a hard-coded one", () => {
		const { container } = render(<WeeklyReviewStrip weeks={fiveWeeks} review={fiveWeeksReview} />);

		const heading = within(strip()).getByRole("heading", { name: "Weekly review" });
		expect(heading.id).not.toBe("weekly-review");
		expect(container.querySelector('[aria-labelledby="weekly-review"]')).toBeNull();
	});

	// passes-at-base: the week-to-date line keeps deriving from the weeks
	it("names the week to date when the last week is clipped", () => {
		const clipped = [...fiveWeeks.slice(0, 4), { ...fiveWeeks[4], days: 3, daysWithData: 3 }];
		const review: WeeklyReviewDto = {
			weekStart: "2026-10-26",
			baselineWeeks: 3,
			metrics: [
				{ metric: "totalLoad", value: 350, change: 50, mean: 200 },
				{ metric: "runDistanceKm", value: 36, change: 6, mean: 20 },
				{ metric: "strengthSessions", value: 4, change: 1, mean: 2 },
				{ metric: "hrvLastNightMs", value: 64, change: 4, mean: 50 },
				{ metric: "sleepS", value: 42000, change: 2000, mean: 38000 },
				{ metric: "weightKg", value: 83, change: 1, mean: 81 },
			],
		};
		render(<WeeklyReviewStrip weeks={clipped} review={review} />);

		// W is now 2026-10-26; the baseline is the three full weeks before it.
		expect(within(strip()).getByText("week of Oct 26")).toBeInTheDocument();
		expect(tile("Total load")).toBe("Total load350.0+50.0mean of the 3 weeks before: 200.0");
		expect(within(strip()).getByText("week to date: 400.0 load · 6 runs · 3d")).toBeInTheDocument();
	});

	// passes-at-base: the strip says so in fewer than two full weeks
	it("says there is nothing to compare in fewer than two full weeks", () => {
		render(<WeeklyReviewStrip weeks={[week("2026-11-02", { from: "2026-11-02", to: "2026-11-04", days: 3, daysWithData: 3, training: { totalLoad: 310.5, runSessions: 2, runDistanceKm: 14.3 } })]} review={null} />);

		expect(within(strip()).getByText(/Nothing to compare/)).toBeInTheDocument();
		expect(within(strip()).queryAllByRole("group")).toHaveLength(0);
	});

	// passes-at-base: the strip says so when every week is empty
	it("says there is nothing to compare when every week is empty", () => {
		render(<WeeklyReviewStrip weeks={[week("2026-11-02", { daysWithData: 0 })]} review={null} />);

		expect(within(strip()).getByText(/Nothing to compare/)).toBeInTheDocument();
		expect(within(strip()).queryAllByRole("group")).toHaveLength(0);
	});
});
