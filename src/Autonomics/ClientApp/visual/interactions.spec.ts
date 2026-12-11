import { expect, expectShot, test, themeOf } from "./support/test";

test.use({ scenario: "garmin-expired" });

test("garmin login dialog at the password step", async ({ page }, testInfo) => {
	test.skip(themeOf(testInfo.project.name) === "dark", "the dialog is shot in the light theme only, to keep the baselines few");
	await page.goto("/autonomics/");
	await page.getByRole("button", { name: "Log in" }).click();
	await expect(page.getByLabel("Password")).toBeVisible();
	await expectShot(page, "garmin-login");
});
