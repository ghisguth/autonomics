import type { StrengthExerciseSetting } from "../api/types";
import type { FieldErrors } from "./form";

/** The text in each input of one exercise row; numbers stay text until the save, so a half-typed value survives. */
export interface StrengthDraft {
	exercise: string;
	minReps: string;
	maxReps: string;
	incrementKg: string;
}

export type StrengthField = keyof StrengthDraft;

const strengthFieldKeys: readonly StrengthField[] = ["exercise", "minReps", "maxReps", "incrementKg"];

/** The form's field id and the server's error key for one exercise field: `strength.exercises[1].maxReps`. */
export const strengthPath = (index: number, field: StrengthField) => `strength.exercises[${index}].${field}`;

/** The DOM id of an exercise's input. */
export const strengthInputId = (index: number, field: StrengthField) => `strength-${index}-${field}`;

const text = (value: number | null) => (value === null ? "" : String(value));

export function toStrengthDraft(setting: StrengthExerciseSetting): StrengthDraft {
	return {
		exercise: setting.exercise,
		minReps: String(setting.minReps),
		maxReps: String(setting.maxReps),
		incrementKg: text(setting.incrementKg),
	};
}

export const toStrengthDrafts = (exercises: readonly StrengthExerciseSetting[]): StrengthDraft[] => exercises.map(toStrengthDraft);

/** A new exercise row: unnamed and rangeless until typed. */
export const blankStrength = (): StrengthDraft => ({ exercise: "", minReps: "", maxReps: "", incrementKg: "" });

export function strengthPristine(drafts: readonly StrengthDraft[], loaded: readonly StrengthExerciseSetting[]): boolean {
	return JSON.stringify(drafts) === JSON.stringify(toStrengthDrafts(loaded));
}

/** The exercises for the PUT body, or the errors keyed by {@link strengthPath}. The bounds are the server's to judge. */
export function toStrengthExercises(drafts: readonly StrengthDraft[]): { exercises: StrengthExerciseSetting[] } | { errors: FieldErrors } {
	const errors: FieldErrors = {};
	const parsed = drafts.map((draft, index) => ({
		exercise: parseName(draft.exercise, index, errors),
		minReps: parseWhole(draft.minReps, index, "minReps", errors),
		maxReps: parseWhole(draft.maxReps, index, "maxReps", errors),
		incrementKg: parseIncrement(draft.incrementKg, index, errors),
	}));
	if (Object.keys(errors).length > 0) {
		return { errors };
	}

	// With no field in error every parse above returned a value; the nullability is the parser's shape, not a state.
	return {
		exercises: parsed.map((draft) => ({ exercise: draft.exercise!, minReps: draft.minReps!, maxReps: draft.maxReps!, incrementKg: draft.incrementKg })),
	};
}

function parseName(value: string, index: number, errors: FieldErrors): string | null {
	const trimmed = value.trim();
	if (trimmed === "") {
		errors[strengthPath(index, "exercise")] = "Required";
		return null;
	}

	return trimmed;
}

function parseWhole(value: string, index: number, field: "minReps" | "maxReps", errors: FieldErrors): number | null {
	const trimmed = value.trim();
	if (trimmed === "") {
		errors[strengthPath(index, field)] = "Required";
		return null;
	}

	const number = Number(trimmed);
	if (!Number.isInteger(number)) {
		errors[strengthPath(index, field)] = "Enter a whole number";
		return null;
	}

	return number;
}

function parseIncrement(value: string, index: number, errors: FieldErrors): number | null {
	const trimmed = value.trim();
	if (trimmed === "") {
		return null;
	}

	const number = Number(trimmed);
	if (!Number.isFinite(number)) {
		errors[strengthPath(index, "incrementKg")] = "Enter a number";
		return null;
	}

	return number;
}

const strengthPathPattern = /^strength\.exercises\[(\d+)\]\.(\w+)$/i;

/** Resolves a server error key to an exercise field id (case-insensitive), or null when no exercise row has that field. */
export function matchStrengthPath(key: string, exerciseCount: number): string | null {
	const match = strengthPathPattern.exec(key);
	if (match === null) {
		return null;
	}

	const index = Number(match[1]);
	const field = strengthFieldKeys.find((candidate) => candidate.toLowerCase() === match[2].toLowerCase());
	return field === undefined || index >= exerciseCount ? null : strengthPath(index, field);
}
