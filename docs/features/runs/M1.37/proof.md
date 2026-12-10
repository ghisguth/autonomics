# M1.37 proof: browser evidence

Local stack only: the lane's Vite (port 5274, https) and a Base worktree's Vite (port 5275) with the API requests
(GET only, everything else aborted) routed to the local Rancher Desktop deployment. Run under the dev-server lock.
Columns: scrollWidth, clientWidth, scrollHeight, footer bottom, header height, row 1 height, row 1 top, nav top.
The local deployment's data differs from autonomics.example, so Base numbers differ a little from the brief's (header 257).
Chromium and WebKit, 375x812 and 1280x800. Row 1 with an injected 44 px fifth slot at 375 and 320 is the last block.

## Before (Base f47a5a2)
```
base chromium 375 /                      sw cw sh footer header row1 row1top navtop = 399 375 3577 1472 257 108 0 108
base chromium 375 /summary               sw cw sh footer header row1 row1top navtop = 448 375 3050 3050 257 108 0 108
base chromium 375 /runs                  sw cw sh footer header row1 row1top navtop = 375 375 4547 4547 257 108 0 108
base chromium 375 /strength              sw cw sh footer header row1 row1top navtop = 375 375 2178 2178 257 108 0 108
base chromium 375 /wellness              sw cw sh footer header row1 row1top navtop = 489 375 4001 4001 257 108 0 108
base chromium 375 /wellness?family=load  sw cw sh footer header row1 row1top navtop = 543 375 3518 3518 257 108 0 108
base chromium 375 /body                  sw cw sh footer header row1 row1top navtop = 499 375 1512 1512 257 108 0 108
base chromium 375 /settings              sw cw sh footer header row1 row1top navtop = 375 375 13059 13059 153 108 0 108
base chromium 1280 /                      sw cw sh footer header row1 row1top navtop = 1280 1280 2933 808 89 44 0 44
base chromium 1280 /summary               sw cw sh footer header row1 row1top navtop = 1280 1280 1802 1802 89 44 0 44
base chromium 1280 /runs                  sw cw sh footer header row1 row1top navtop = 1280 1280 3207 3207 89 44 0 44
base chromium 1280 /strength              sw cw sh footer header row1 row1top navtop = 1280 1280 800 800 89 44 0 44
base chromium 1280 /wellness              sw cw sh footer header row1 row1top navtop = 1280 1280 3709 3709 89 44 0 44
base chromium 1280 /wellness?family=load  sw cw sh footer header row1 row1top navtop = 1280 1280 3226 3226 89 44 0 44
base chromium 1280 /body                  sw cw sh footer header row1 row1top navtop = 1280 1280 1324 1324 89 44 0 44
base chromium 1280 /settings              sw cw sh footer header row1 row1top navtop = 1280 1280 5347 5347 89 44 0 44
base chromium 375 fifth-slot row1=108 name=100
base chromium 320 fifth-slot row1=128 name=100
base webkit 375 /                      sw cw sh footer header row1 row1top navtop = 399 375 3577 1472 257 108 0 108
base webkit 375 /summary               sw cw sh footer header row1 row1top navtop = 448 375 3050 3050 257 108 0 108
base webkit 375 /runs                  sw cw sh footer header row1 row1top navtop = 375 375 4546 4546 257 108 0 108
base webkit 375 /strength              sw cw sh footer header row1 row1top navtop = 375 375 2178 2178 257 108 0 108
base webkit 375 /wellness              sw cw sh footer header row1 row1top navtop = 489 375 4001 4001 257 108 0 108
base webkit 375 /wellness?family=load  sw cw sh footer header row1 row1top navtop = 543 375 3518 3518 257 108 0 108
base webkit 375 /body                  sw cw sh footer header row1 row1top navtop = 499 375 1512 1512 257 108 0 108
base webkit 375 /settings              sw cw sh footer header row1 row1top navtop = 375 375 13059 13059 153 108 0 108
base webkit 375 fifth-slot row1=108 name=100
base webkit 320 fifth-slot row1=128 name=100
```

## After (HEAD)
```
head chromium 375 /                      sw cw sh footer header row1 row1top navtop = 375 375 1348 1348 89 44 0 44
head chromium 375 /summary               sw cw sh footer header row1 row1top navtop = 375 375 2926 2926 89 44 0 44
head chromium 375 /runs                  sw cw sh footer header row1 row1top navtop = 375 375 4423 4423 89 44 0 44
head chromium 375 /strength              sw cw sh footer header row1 row1top navtop = 375 375 2054 2054 89 44 0 44
head chromium 375 /wellness              sw cw sh footer header row1 row1top navtop = 375 375 3877 3877 89 44 0 44
head chromium 375 /wellness?family=load  sw cw sh footer header row1 row1top navtop = 375 375 3394 3394 89 44 0 44
head chromium 375 /body                  sw cw sh footer header row1 row1top navtop = 375 375 1388 1388 89 44 0 44
head chromium 375 /settings              sw cw sh footer header row1 row1top navtop = 375 375 12995 12995 89 44 0 44
head chromium 1280 /                      sw cw sh footer header row1 row1top navtop = 1280 1280 808 808 89 44 0 44
head chromium 1280 /summary               sw cw sh footer header row1 row1top navtop = 1280 1280 1802 1802 89 44 0 44
head chromium 1280 /runs                  sw cw sh footer header row1 row1top navtop = 1280 1280 3207 3207 89 44 0 44
head chromium 1280 /strength              sw cw sh footer header row1 row1top navtop = 1280 1280 1684 1684 89 44 0 44
head chromium 1280 /wellness              sw cw sh footer header row1 row1top navtop = 1280 1280 3709 3709 89 44 0 44
head chromium 1280 /wellness?family=load  sw cw sh footer header row1 row1top navtop = 1280 1280 3226 3226 89 44 0 44
head chromium 1280 /body                  sw cw sh footer header row1 row1top navtop = 1280 1280 1324 1324 89 44 0 44
head chromium 1280 /settings              sw cw sh footer header row1 row1top navtop = 1280 1280 5347 5347 89 44 0 44
head chromium 375 fifth-slot row1=44 name=123
head chromium 320 fifth-slot row1=44 name=68
head webkit 375 /                      sw cw sh footer header row1 row1top navtop = 375 375 1348 1348 89 44 0 44
head webkit 375 /summary               sw cw sh footer header row1 row1top navtop = 375 375 2926 2926 89 44 0 44
head webkit 375 /runs                  sw cw sh footer header row1 row1top navtop = 375 375 4422 4422 89 44 0 44
head webkit 375 /strength              sw cw sh footer header row1 row1top navtop = 375 375 2054 2054 89 44 0 44
head webkit 375 /wellness              sw cw sh footer header row1 row1top navtop = 375 375 3877 3877 89 44 0 44
head webkit 375 /wellness?family=load  sw cw sh footer header row1 row1top navtop = 375 375 3394 3394 89 44 0 44
head webkit 375 /body                  sw cw sh footer header row1 row1top navtop = 375 375 1388 1388 89 44 0 44
head webkit 375 /settings              sw cw sh footer header row1 row1top navtop = 375 375 12995 12995 89 44 0 44
head webkit 375 fifth-slot row1=44 name=123
head webkit 320 fifth-slot row1=44 name=68
```
WebKit at 1280 matches Chromium at 1280 and Base: header 89, row 1 44 px at top 0, nav top 44 on every route.
(Base's / at 1280 shows scrollHeight 2933 against footer 808: the sr-only table; HEAD 808 = 808.)

Screenshots (Chromium, 375x812, HEAD): `shots/head-375-dashboard.png`, `shots/head-375-wellness.png`,
`shots/head-375-sheet.png`; Base: `shots/base-375-dashboard.png`, `shots/base-375-wellness.png`.

## Script
Needs Playwright 1.61 resolvable as `playwright` (for example `npx -p playwright@1.61 node`, never added to
`package.json`). Run: `node evidence.mjs <port> <label> <shotDir>` with the Vite of the tree on `<port>`.
```js
// usage: node evidence.mjs <port> <label> [shotDir]
import { chromium, webkit } from "playwright";

const [port, label, shotDir] = process.argv.slice(2);
const routes = ["/", "/summary", "/runs", "/strength", "/wellness", "/wellness?family=load", "/body", "/settings"];
const sizes = [[375, 812], [1280, 800]];

async function open(browser, width, height) {
	const context = await browser.newContext({
		viewport: { width, height }, ignoreHTTPSErrors: true, deviceScaleFactor: 1,
	});
	await context.route("**/autonomics/api/**", async (route) => {
		const request = route.request();
		if (request.method() !== "GET") {
			return route.abort();
		}
		const url = request.url().replace(/^https:\/\/localhost:\d+/, "https://localhost");
		try {
			return await route.fulfill({ response: await route.fetch({ url }) });
		} catch {
			return route.abort();
		}
	});
	return context;
}

const measure = () => {
	const header = document.querySelector("header");
	const row1 = header.firstElementChild.getBoundingClientRect();
	const nav = header.querySelector("nav").getBoundingClientRect();
	const footer = document.querySelector("footer").getBoundingClientRect();
	const root = document.documentElement;
	const r = Math.round;
	return [root.scrollWidth, root.clientWidth, root.scrollHeight, r(footer.bottom + scrollY),
		r(header.getBoundingClientRect().height), r(row1.height), r(row1.top), r(nav.top)].join(" ");
};

for (const [name, engine] of [["chromium", chromium], ["webkit", webkit]]) {
	const browser = await engine.launch();
	for (const [w, h] of sizes) {
		const context = await open(browser, w, h);
		const page = await context.newPage();
		for (const route of routes) {
			await page.goto(`https://localhost:${port}/autonomics${route}`, { waitUntil: "networkidle" });
			await page.waitForTimeout(300);
			const cells = await page.evaluate(measure);
			console.log(`${label} ${name} ${w} ${route.padEnd(22)} sw cw sh footer header row1 row1top navtop = ${cells}`);
			if (shotDir && name === "chromium" && w === 375 && ["/", "/wellness"].includes(route)) {
				await page.screenshot({ path: `${shotDir}/${label}-375${route === "/" ? "-dashboard" : "-wellness"}.png` });
			}
		}
		if (w === 375) {
			await page.goto(`https://localhost:${port}/autonomics/`, { waitUntil: "networkidle" });
			const open = page.getByRole("button", { name: /^Change date range/ });
			if (await open.count()) {
				await open.click();
				await page.waitForTimeout(300);
				if (shotDir && name === "chromium") {
					await page.screenshot({ path: `${shotDir}/${label}-375-sheet.png` });
				}
			}
		}
		await context.close();
	}
	// row 1 with an injected 44 px fifth slot at 375 and 320
	for (const w of [375, 320]) {
		const context = await open(browser, w, 812);
		const page = await context.newPage();
		await page.goto(`https://localhost:${port}/autonomics/`, { waitUntil: "networkidle" });
		await page.evaluate(() => {
			const slot = document.createElement("button");
			slot.className = "h-11 w-11 shrink-0";
			document.querySelector("header").firstElementChild.append(slot);
		});
		const row1 = await page.evaluate(() =>
			Math.round(document.querySelector("header").firstElementChild.getBoundingClientRect().height));
		const nameWidth = await page.evaluate(() =>
			Math.round(document.querySelector("header span").getBoundingClientRect().width));
		console.log(`${label} ${name} ${w} fifth-slot row1=${row1} name=${nameWidth}`);
		await context.close();
	}
	await browser.close();
}
```
