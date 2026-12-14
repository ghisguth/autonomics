import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { WeeklyRollupDto } from "../api/types";
import { WeeklyReviewStrip } from "./WeeklyReviewStrip";
import { week } from "./testFixtures";

/** Five full weeks of invented values: the last is the latest complete week W, the four before it are the mean baseline. */
const fiveWeeks: WeeklyRollupDto[] = [
	week("2026-10-05", { training: { totalLoad: 100, runDistanceKm: 10, runSessions: 2, strengthSessions: 1 }, wellness: { hrvLastNightMs: 40, sleepS: 252_000 }, body: { weightKg: 80 } }),
	week("2026-10-12", { training: { totalLoad: 200, runDistanceKm: 20, runSessions: 3, strengthSessions: 2 }, wellness: { hrvLastNightMs: 50, sleepS: 266_000 }, body: { weightKg: 81 } }),
	week("2026-10-19", { training: { totalLoad: 300, runDistanceKm: 30, runSessions: 4, strengthSessions: 3 }, wellness: { hrvLastNightMs: 60, sleepS: 280_000 }, body: { weightKg: 82 } }),
	week("2026-10-26", { training: { totalLoad: 350, runDistanceKm: 36, runSessions: 5, strengthSessions: 4 }, wellness: { hrvLastNightMs: 64, sleepS: 294_000 }, body: { weightKg: 83 } }),
	week("2026-11-02", { training: { totalLoad: 400, runDistanceKm: 40, runSessions: 6, strengthSessions: 5 }, wellness: { hrvLastNightMs: 70, sleepS: 308_000 }, body: { weightKg: 84 } }),
];

const strip = () => screen.getByRole("group", { name: "Weekly review" });
const tile = (name: string) => within(strip()).getByRole("group", { name }).textContent?.replace(/\s+/g, " ").trim();

describe("WeeklyReviewStrip", () => {
	it("compares the latest complete week with the prior week and the 4-week mean", () => {
		render(<WeeklyReviewStrip weeks={fiveWeeks} />);

		expect(within(strip()).getByText("week of Nov 2")).toBeInTheDocument();
		expect(tile("Total load")).toBe("Total load400.0+50.04-week mean: 237.5");
		expect(tile("Run")).toBe("Run40.0 km+4.0 km4-week mean: 24.0 km");
		expect(tile("Strength")).toBe("Strength5+14-week mean: 2.5");
		expect(tile("HRV")).toBe("HRV70.0 ms+6.0 ms4-week mean: 53.5 ms");
		expect(tile("Sleep")).toBe("Sleep12h 13m+33m4-week mean: 10h 50m");
		expect(tile("Weight")).toBe("Weight84.0 kg+1.0 kg4-week mean: 81.5 kg");
	});

	it("names the week to date when the last week is clipped", () => {
		const clipped = [...fiveWeeks.slice(0, 4), { ...fiveWeeks[4], days: 3, daysWithData: 3 }];
		render(<WeeklyReviewStrip weeks={clipped} />);

		// W is now 2026-10-26; the baseline is the three full weeks before it.
		expect(within(strip()).getByText("week of Oct 26")).toBeInTheDocument();
		expect(tile("Total load")).toBe("Total load350.0+50.0mean of the 3 weeks before: 200.0");
		expect(within(strip()).getByText("week to date: 400.0 load · 6 runs · 3d")).toBeInTheDocument();
	});

	it("says there is nothing to compare in fewer than two full weeks", () => {
		render(<WeeklyReviewStrip weeks={[week("2026-11-02", { from: "2026-11-02", to: "2026-11-04", days: 3, daysWithData: 3, training: { totalLoad: 310.5, runSessions: 2, runDistanceKm: 14.3 } })]} />);

		expect(within(strip()).getByText(/Nothing to compare/)).toBeInTheDocument();
		expect(within(strip()).queryAllByRole("group")).toHaveLength(0);
	});

	it("says there is nothing to compare when every week is empty", () => {
		render(<WeeklyReviewStrip weeks={[week("2026-11-02", { daysWithData: 0 })]} />);

		expect(within(strip()).getByText(/Nothing to compare/)).toBeInTheDocument();
		expect(within(strip()).queryAllByRole("group")).toHaveLength(0);
	});
});
