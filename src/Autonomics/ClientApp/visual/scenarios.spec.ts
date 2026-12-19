import { FROZEN_NOW } from "./fixtures/clock";
import { expect, expectShot, settle, test, themeOf } from "./support/test";

test.describe("red-day", () => {
	test.use({ scenario: "red-day" });

	test("dashboard", async ({ page }) => {
		await page.goto("/autonomics/");
		await expectShot(page, "red-day-dashboard");
	});
});

test.describe("empty", () => {
	test.use({ scenario: "empty" });

	test("dashboard", async ({ page }) => {
		await page.goto("/autonomics/");
		await expect(page.getByRole("heading", { name: "Getting started" })).toBeVisible();
		await expectShot(page, "empty-dashboard");
	});

	test("summary", async ({ page }) => {
		await page.goto("/autonomics/summary");
		await expectShot(page, "empty-summary");
	});

	test("wellness", async ({ page }) => {
		await page.goto("/autonomics/wellness");
		await expectShot(page, "empty-wellness");
	});

	// A Body tab with no reading in range shows the notice alone (M4.30).
	test("body-tape", async ({ page }, testInfo) => {
		test.skip(themeOf(testInfo.project.name) === "dark", "families are shot in the light theme only, to keep the baselines few");
		await page.goto("/autonomics/body?family=tape");
		await expect(page.getByRole("link", { name: "Show it" })).toBeVisible();
		await expectShot(page, "empty-body-tape");
	});
});

test.describe("garmin-expired", () => {
	test.use({ scenario: "garmin-expired" });

	test("dashboard", async ({ page }) => {
		await page.goto("/autonomics/");
		await expect(page.getByText("Garmin session expired")).toBeVisible();
		await expectShot(page, "garmin-expired-dashboard");
	});
});

// The QueryClient retries a failed read once (about a second), so the shot waits for the page's alert.
test.describe("api-error", () => {
	test.use({ scenario: "api-error" });

	test("dashboard", async ({ page }) => {
		await page.goto("/autonomics/");
		// The throttle and the snapshot's runs read both fail: two alerts, so the shot waits for both.
		await expect(page.locator('[role="alert"]')).toHaveCount(2, { timeout: 10_000 });
		await expectShot(page, "api-error-dashboard");
	});

	test("runs", async ({ page }) => {
		await page.goto("/autonomics/runs");
		await expect(page.locator('[role="alert"]')).toBeVisible({ timeout: 10_000 });
		await expectShot(page, "api-error-runs");
	});
});

// Away from home on cellular: navigator.onLine stays true, but every API request fails to reach the server.
test.describe("offline", () => {
	test("dashboard", async ({ page }) => {
		await page.goto("/autonomics/");
		await settle(page);
		await expect(page.getByRole("button", { name: "Sync now" })).toBeEnabled();

		// Simulate leaving home after the previous fetch went stale (> 30 s) so the cold start probes the unreachable server.
		await page.clock.setFixedTime(new Date(Date.parse(FROZEN_NOW) + 60_000));
		await page.route("**/autonomics/api/**", (route) => route.abort());
		await page.reload();

		expect(await page.evaluate(() => navigator.onLine)).toBe(true);
		const banner = page.getByRole("region", { name: "Offline mode" });
		await expect(banner).toBeVisible({ timeout: 10_000 });
		await expect(banner).toContainText("Offline · data from ");
		const syncButton = page.getByRole("button", { name: "Sync now" });
		await expect(syncButton).toBeDisabled();
		await expect(syncButton).toHaveAttribute("title", "needs the home network");
		await expectShot(page, "offline-dashboard");
	});
});
