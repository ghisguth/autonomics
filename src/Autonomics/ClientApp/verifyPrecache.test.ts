import { describe, expect, it } from "vitest";
import { findPrecacheIssues } from "./vite.config";

describe("findPrecacheIssues", () => {
	it("returns empty arrays when every expected entry appears once", () => {
		const sw = 'self.__WB_MANIFEST=[{url:"index.html",revision:"1"},{url:\'assets/app.js\',revision:null},{url:"manifest.webmanifest",revision:"2"}];';
		expect(findPrecacheIssues(sw, ["index.html", "assets/app.js"])).toEqual({
			missing: [],
			duplicates: [],
		});
	});

	it("reports missing expected entries", () => {
		const sw = 'self.__WB_MANIFEST=[{url:"index.html",revision:"1"}];';
		expect(findPrecacheIssues(sw, ["index.html", "assets/app.js", "assets/vendor.js"])).toEqual({
			missing: ["assets/app.js", "assets/vendor.js"],
			duplicates: [],
		});
	});

	it("reports duplicate entries for double-quoted, single-quoted, and mixed-quote URLs", () => {
		const sw = ['{url:"a",revision:"1"}', '{url:"a",revision:"2"}', "{url:'b',revision:'1'}", "{url:'b',revision:'2'}", '{url:"c",revision:"1"}', "{url:'c',revision:'2'}", '{url:"d",revision:"1"}'].join(",");

		expect(findPrecacheIssues(sw, ["a", "b", "c", "d"])).toEqual({
			missing: [],
			duplicates: ["a", "b", "c"],
		});
	});
});
