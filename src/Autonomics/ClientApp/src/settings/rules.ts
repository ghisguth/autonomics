import type { RunClassificationRule, WorkoutType } from "../api/types";
import type { FieldErrors } from "./form";

/** The text in each input of one rule row; numbers stay text until the save, so a half-typed value survives. */
export interface RuleDraft {
	name: string;
	workoutType: WorkoutType;
	typeKeys: string;
	minDistanceM: string;
	maxDistanceM: string;
	minDurationS: string;
	maxDurationS: string;
	minElevationGainMPerKm: string;
	maxElevationGainMPerKm: string;
	zone: string;
	minZoneS: string;
	structuredWorkout: StructuredChoice;
	namePattern: string;
}

export type StructuredChoice = "any" | "structured" | "unstructured";
export type RuleField = keyof RuleDraft;

type NumberRuleField = "minDistanceM" | "maxDistanceM" | "minDurationS" | "maxDurationS" | "minElevationGainMPerKm" | "maxElevationGainMPerKm" | "zone" | "minZoneS";

export const numberRuleFields: readonly { key: NumberRuleField; label: string; kind: "int" | "decimal" }[] = [
	{ key: "minDistanceM", label: "Min distance (m)", kind: "decimal" },
	{ key: "maxDistanceM", label: "Max distance (m)", kind: "decimal" },
	{ key: "minDurationS", label: "Min duration (s)", kind: "decimal" },
	{ key: "maxDurationS", label: "Max duration (s)", kind: "decimal" },
	{ key: "minElevationGainMPerKm", label: "Min elevation gain (m/km)", kind: "decimal" },
	{ key: "maxElevationGainMPerKm", label: "Max elevation gain (m/km)", kind: "decimal" },
	{ key: "zone", label: "HR zone (1-5)", kind: "int" },
	{ key: "minZoneS", label: "Min zone seconds", kind: "int" },
];

const ruleFieldKeys: readonly RuleField[] = ["name", "workoutType", "typeKeys", ...numberRuleFields.map((field) => field.key), "structuredWorkout", "namePattern"];

/** The form's field id and the server's error key for one rule field: `runClassification.rules[1].namePattern`. */
export const rulePath = (index: number, field: RuleField) => `runClassification.rules[${index}].${field}`;

/** The DOM id of a rule's input. */
export const ruleInputId = (index: number, field: RuleField) => `rule-${index}-${field}`;

const text = (value: number | null) => (value === null ? "" : String(value));

export function toRuleDraft(rule: RunClassificationRule): RuleDraft {
	return {
		name: rule.name,
		workoutType: rule.workoutType,
		typeKeys: rule.typeKeys.join(", "),
		minDistanceM: text(rule.minDistanceM),
		maxDistanceM: text(rule.maxDistanceM),
		minDurationS: text(rule.minDurationS),
		maxDurationS: text(rule.maxDurationS),
		minElevationGainMPerKm: text(rule.minElevationGainMPerKm),
		maxElevationGainMPerKm: text(rule.maxElevationGainMPerKm),
		zone: text(rule.zone),
		minZoneS: text(rule.minZoneS),
		structuredWorkout: rule.structuredWorkout === null ? "any" : rule.structuredWorkout ? "structured" : "unstructured",
		namePattern: rule.namePattern ?? "",
	};
}

export const toRuleDrafts = (rules: readonly RunClassificationRule[]): RuleDraft[] => rules.map(toRuleDraft);

/** A new rule row: a named `other` rule that matches nothing in particular until it is narrowed. */
export const blankRule = (): RuleDraft =>
	toRuleDraft({
		name: "",
		workoutType: "other",
		typeKeys: [],
		minDistanceM: null,
		maxDistanceM: null,
		minDurationS: null,
		maxDurationS: null,
		minElevationGainMPerKm: null,
		maxElevationGainMPerKm: null,
		zone: null,
		minZoneS: null,
		structuredWorkout: null,
		namePattern: null,
	});

export function rulesPristine(drafts: readonly RuleDraft[], loaded: readonly RunClassificationRule[]): boolean {
	return JSON.stringify(drafts) === JSON.stringify(toRuleDrafts(loaded));
}

export function moveRule<T>(items: readonly T[], index: number, offset: -1 | 1): T[] {
	const target = index + offset;
	if (target < 0 || target >= items.length) {
		return [...items];
	}

	const next = [...items];
	[next[index], next[target]] = [next[target], next[index]];
	return next;
}

function parseNumber(value: string, kind: "int" | "decimal"): { value: number | null } | { error: string } {
	const trimmed = value.trim();
	if (trimmed === "") {
		return { value: null };
	}

	const number = Number(trimmed);
	if (!Number.isFinite(number)) {
		return { error: "Enter a number" };
	}

	return kind === "int" && !Number.isInteger(number) ? { error: "Enter a whole number" } : { value: number };
}

/** The rules for the PUT body, or the errors keyed by {@link rulePath}. Ranges, names and regexes are the server's to judge. */
export function toRules(drafts: readonly RuleDraft[]): { rules: RunClassificationRule[] } | { errors: FieldErrors } {
	const errors: FieldErrors = {};
	const rules = drafts.map((draft, index) => {
		const numbers: Record<NumberRuleField, number | null> = { minDistanceM: null, maxDistanceM: null, minDurationS: null, maxDurationS: null, minElevationGainMPerKm: null, maxElevationGainMPerKm: null, zone: null, minZoneS: null };
		for (const field of numberRuleFields) {
			const parsed = parseNumber(draft[field.key], field.kind);
			if ("error" in parsed) {
				errors[rulePath(index, field.key)] = parsed.error;
			} else {
				numbers[field.key] = parsed.value;
			}
		}

		const rule: RunClassificationRule = {
			name: draft.name.trim(),
			workoutType: draft.workoutType,
			typeKeys: draft.typeKeys
				.split(",")
				.map((key) => key.trim())
				.filter((key) => key !== ""),
			...numbers,
			structuredWorkout: draft.structuredWorkout === "any" ? null : draft.structuredWorkout === "structured",
			namePattern: draft.namePattern.trim() === "" ? null : draft.namePattern,
		};
		return rule;
	});

	return Object.keys(errors).length > 0 ? { errors } : { rules };
}

const rulePathPattern = /^runClassification\.rules\[(\d+)\]\.(\w+)$/i;

/** Resolves a server error key to a rule field id (case-insensitive), or null when no rule row has that field. */
export function matchRulePath(key: string, ruleCount: number): string | null {
	const match = rulePathPattern.exec(key);
	if (match === null) {
		return null;
	}

	const index = Number(match[1]);
	const field = ruleFieldKeys.find((candidate) => candidate.toLowerCase() === match[2].toLowerCase());
	return field === undefined || index >= ruleCount ? null : rulePath(index, field);
}
