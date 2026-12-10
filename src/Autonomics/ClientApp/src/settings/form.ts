import type { ApiError } from "../api/client";
import type { SettingsDto, TargetSettings, ThrottleSettings } from "../api/types";
import { targetFields, targetPath, throttleGroups, throttlePath } from "./fields";
import { matchRulePath } from "./rules";

/** Field id to the text in its input. */
export type FormValues = Record<string, string>;
/** Field id to its message. */
export type FieldErrors = Record<string, string>;

const throttleFields = throttleGroups.flatMap((group) => group.fields);
const fieldIds = [...throttleFields.map((field) => throttlePath(field.key)), ...targetFields.map((field) => targetPath(field.key))];

/** The text each input starts with; a null target is an empty input. */
export function toValues(settings: SettingsDto): FormValues {
	const values: FormValues = {};
	for (const field of throttleFields) {
		values[throttlePath(field.key)] = String(settings.throttle[field.key]);
	}

	for (const field of targetFields) {
		const target = settings.targets[field.key];
		values[targetPath(field.key)] = target === null ? "" : String(target);
	}

	return values;
}

export function isPristine(values: FormValues, settings: SettingsDto): boolean {
	const initial = toValues(settings);
	return Object.keys(initial).every((id) => values[id] === initial[id]);
}

/**
 * The PUT body: the loaded settings with only `throttle` and `targets` replaced, so the rules survive. A throttle field
 * must be a number (a whole one where the model is an integer); an empty target is `null`. Otherwise the field errors.
 */
export function toRequest(loaded: SettingsDto, values: FormValues): { settings: SettingsDto } | { errors: FieldErrors } {
	const errors: FieldErrors = {};
	const throttle: ThrottleSettings = { ...loaded.throttle };
	for (const field of throttleFields) {
		const id = throttlePath(field.key);
		const text = values[id].trim();
		const number = Number(text);
		if (text === "") {
			errors[id] = "Required";
		} else if (!Number.isFinite(number)) {
			errors[id] = "Enter a number";
		} else if (field.kind === "int" && !Number.isInteger(number)) {
			errors[id] = "Enter a whole number";
		} else {
			throttle[field.key] = number;
		}
	}

	const targets: TargetSettings = { ...loaded.targets };
	for (const field of targetFields) {
		const id = targetPath(field.key);
		const text = values[id].trim();
		const number = Number(text);
		if (text === "") {
			targets[field.key] = null;
		} else if (!Number.isFinite(number)) {
			errors[id] = "Enter a number";
		} else {
			targets[field.key] = number;
		}
	}

	return Object.keys(errors).length > 0 ? { errors } : { settings: { ...loaded, throttle, targets } };
}

/** Splits a 400's `errors` into messages for known fields and rule fields (a leading `$.` stripped) and lines for everything else. */
export function splitProblem(error: ApiError, ruleCount = 0): { fields: FieldErrors; others: string[] } {
	const known = new Map(fieldIds.map((id) => [id.toLowerCase(), id]));
	const fields: FieldErrors = {};
	const others: string[] = [];
	for (const [key, messages] of Object.entries(error.errors ?? {})) {
		const bare = key.replace(/^\$\./, "");
		const id = known.get(bare.toLowerCase()) ?? matchRulePath(bare, ruleCount) ?? undefined;
		if (id === undefined) {
			others.push(`${key}: ${messages.join(" ")}`);
		} else {
			fields[id] = messages.join(" ");
		}
	}

	return { fields, others };
}
