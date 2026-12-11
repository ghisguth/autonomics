import { expectShot, test } from "./support/test";

test("dashboard", async ({ page }) => {
	await page.goto("/autonomics/");
	await expectShot(page, "dashboard");
});
