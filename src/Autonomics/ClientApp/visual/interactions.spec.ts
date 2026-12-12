import { expect, expectShot, test, themeOf } from "./support/test";

test.use({ scenario: "garmin-expired" });

test("garmin login dialog at the password step", async ({ page }, testInfo) => {
	test.skip(themeOf(testInfo.project.name) === "dark", "the dialog is shot in the light theme only, to keep the baselines few");
	await page.goto("/autonomics/");
	await page.getByRole("button", { name: "Log in" }).click();
	await expect(page.getByLabel("Password")).toBeVisible();
	await expectShot(page, "garmin-login");
});

test.describe("sync-failed", () => {
	test.use({ scenario: "sync-failed" });

	test("sync details sheet", async ({ page }, testInfo) => {
		test.skip(themeOf(testInfo.project.name) === "dark", "the sheet is shot in the light theme only, to keep the baselines few");
		await page.goto("/autonomics/");
		await page.getByRole("button", { name: /Sync partly done/ }).click();
		await expect(page.getByRole("dialog", { name: "Last sync" })).toBeVisible();
		await expectShot(page, "sync-details");
	});
});
