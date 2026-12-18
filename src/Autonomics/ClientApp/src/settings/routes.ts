import type { RunRouteRule } from "../api/types";
import type { FieldErrors } from "./form";

/** The text in each input of one route row; numbers stay text until the save, so a half-typed value survives. */
export interface RouteDraft {
	name: string;
	namePattern: string;
	minElevationGainM: string;
	maxElevationGainM: string;
}

export type RouteField = keyof RouteDraft;

const routeFieldKeys: readonly RouteField[] = ["name", "namePattern", "minElevationGainM", "maxElevationGainM"];

/** The form's field id and the server's error key for one route field: `runClassification.routes[1].namePattern`. */
export const routePath = (index: number, field: RouteField) => `runClassification.routes[${index}].${field}`;

/** The DOM id of a route's input. */
export const routeInputId = (index: number, field: RouteField) => `route-${index}-${field}`;

const text = (value: number | null) => (value === null ? "" : String(value));

export function toRouteDraft(rule: RunRouteRule): RouteDraft {
	return {
		name: rule.name,
		namePattern: rule.namePattern ?? "",
		minElevationGainM: text(rule.minElevationGainM),
		maxElevationGainM: text(rule.maxElevationGainM),
	};
}

export const toRouteDrafts = (routes: readonly RunRouteRule[]): RouteDraft[] => routes.map(toRouteDraft);

/** A new route row: unnamed until typed, and matching nothing until its pattern and band are set. */
export const blankRoute = (): RouteDraft => ({ name: "", namePattern: "", minElevationGainM: "", maxElevationGainM: "" });

export function routesPristine(drafts: readonly RouteDraft[], loaded: readonly RunRouteRule[]): boolean {
	return JSON.stringify(drafts) === JSON.stringify(toRouteDrafts(loaded));
}

/** The routes for the PUT body, or the errors keyed by {@link routePath}. The band's order and the regex are the server's to judge. */
export function toRoutes(drafts: readonly RouteDraft[]): { routes: RunRouteRule[] } | { errors: FieldErrors } {
	const errors: FieldErrors = {};
	const routes = drafts.map((draft, index) => ({
		name: draft.name.trim(),
		namePattern: draft.namePattern.trim() === "" ? null : draft.namePattern,
		minElevationGainM: parseClimb(draft.minElevationGainM, index, "minElevationGainM", errors),
		maxElevationGainM: parseClimb(draft.maxElevationGainM, index, "maxElevationGainM", errors),
	}));
	return Object.keys(errors).length > 0 ? { errors } : { routes };
}

function parseClimb(value: string, index: number, field: "minElevationGainM" | "maxElevationGainM", errors: FieldErrors): number | null {
	const trimmed = value.trim();
	if (trimmed === "") {
		return null;
	}

	const number = Number(trimmed);
	if (!Number.isFinite(number)) {
		errors[routePath(index, field)] = "Enter a number";
		return null;
	}

	return number;
}

const routePathPattern = /^runClassification\.routes\[(\d+)\]\.(\w+)$/i;

/** Resolves a server error key to a route field id (case-insensitive), or null when no route row has that field. */
export function matchRoutePath(key: string, routeCount: number): string | null {
	const match = routePathPattern.exec(key);
	if (match === null) {
		return null;
	}

	const index = Number(match[1]);
	const field = routeFieldKeys.find((candidate) => candidate.toLowerCase() === match[2].toLowerCase());
	return field === undefined || index >= routeCount ? null : routePath(index, field);
}
