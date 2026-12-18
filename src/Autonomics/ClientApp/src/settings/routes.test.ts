import { describe, expect, it } from "vitest";
import { blankRoute, matchRoutePath, routePath, toRouteDraft, toRoutes } from "./routes";

describe("routes", () => {
	it("sends blanks as nulls, trims the name and keeps typed climbs", () => {
		const parsed = toRoutes([{ name: "  River bend  ", namePattern: "  (?i)\\briver\\b  ", minElevationGainM: "0", maxElevationGainM: "" }]);

		expect(parsed).toEqual({ routes: [{ name: "River bend", namePattern: "  (?i)\\briver\\b  ", minElevationGainM: 0, maxElevationGainM: null }] });
	});

	it("errors a half-typed climb on its own field and sends nothing", () => {
		const parsed = toRoutes([{ ...blankRoute(), minElevationGainM: "1e" }]);

		expect(parsed).toEqual({ errors: { [routePath(0, "minElevationGainM")]: "Enter a number" } });
	});

	it("round-trips a stored rule into its draft", () => {
		expect(toRouteDraft({ name: "Hills", namePattern: null, minElevationGainM: 100, maxElevationGainM: null })).toEqual({
			name: "Hills",
			namePattern: "",
			minElevationGainM: "100",
			maxElevationGainM: "",
		});
	});

	it("maps a server error key to the route field it names, case-insensitively, and nothing beyond the rows", () => {
		expect(matchRoutePath("runClassification.routes[1].namePattern", 2)).toBe(routePath(1, "namePattern"));
		expect(matchRoutePath("runClassification.routes[0].minELEVATIONGAInm", 1)).toBe(routePath(0, "minElevationGainM"));
		expect(matchRoutePath("runClassification.routes[2].name", 2)).toBeNull();
		expect(matchRoutePath("runClassification.rules[0].name", 2)).toBeNull();
	});
});
