import type { ApiError } from "../api/client";
import { DAY_TAGS } from "../api/types";
import type { RunClassificationSettings, SettingsDto, TargetSettings, ThrottleSettings } from "../api/types";
import { EXCLUDED_TAGS_ID, cadenceLockFields, cadenceLockPath, targetFields, targetPath, throttleGroups, throttlePath, weeklyTemplateFields, z2ComplianceFields, z2Path, type OptionalThrottleKey } from "./fields";
import { matchRoutePath } from "./routes";
import { matchRulePath } from "./rules";
import { matchStrengthPath } from "./strength";
import { matchCalendarPath } from "./trainingCalendar";

/** Field id to the text in its input. */
export type FormValues = Record<string, string>;
/** Field id to its message. */
export type FieldErrors = Record<string, string>;

const throttleFields = throttleGroups.flatMap((group) => group.fields);
const fieldIds = [
	...throttleFields.map((field) => throttlePath(field.key)),
	...targetFields.map((field) => targetPath(field.key)),
	...weeklyTemplateFields.map((field) => targetPath(field.key)),
	...cadenceLockFields.map((field) => cadenceLockPath(field.key)),
	...z2ComplianceFields.map((field) => z2Path(field.key)),
	EXCLUDED_TAGS_ID,
];

/** The text each input starts with; a null target is an empty input, and the excluded day tags are one comma-separated value in enum order. */
export function toValues(settings: SettingsDto): FormValues {
	const values: FormValues = {};
	for (const field of throttleFields) {
		const value = settings.throttle[field.key];
		values[throttlePath(field.key)] = value === null ? "" : String(value);
	}

	values[EXCLUDED_TAGS_ID] = DAY_TAGS.filter((tag) => settings.throttle.baselineExcludedTags.includes(tag)).join(",");

	for (const field of targetFields) {
		const target = settings.targets[field.key];
		values[targetPath(field.key)] = target === null ? "" : String(target);
	}

	for (const field of weeklyTemplateFields) {
		values[targetPath(field.key)] = String(settings.targets[field.key]);
	}

	for (const field of cadenceLockFields) {
		values[cadenceLockPath(field.key)] = String(settings.runClassification[field.key]);
	}

	for (const field of z2ComplianceFields) {
		values[z2Path(field.key)] = String(settings.runClassification[field.key]);
	}

	return values;
}

export function isPristine(values: FormValues, settings: SettingsDto): boolean {
	const initial = toValues(settings);
	return Object.keys(initial).every((id) => values[id] === initial[id]);
}

/**
 * The PUT body: the loaded settings with `throttle`, `targets`, the cadence-lock thresholds and the planned-Z2
 * ceilings replaced, so the rules survive. A throttle field must be a number (a whole one where the model is an
 * integer); an empty target is `null`, and so is an empty optional throttle field. Otherwise the field errors.
 */
export function toRequest(loaded: SettingsDto, values: FormValues): { settings: SettingsDto } | { errors: FieldErrors } {
	const errors: FieldErrors = {};
	const throttle: ThrottleSettings = { ...loaded.throttle };
	for (const field of throttleFields) {
		const id = throttlePath(field.key);
		const text = values[id].trim();
		const number = Number(text);
		if (field.optional === true && text === "") {
			// Only the optional field, whose wire key is nullable, clears to null; the cast narrows the write to that key.
			throttle[field.key as OptionalThrottleKey] = null;
		} else if (text === "") {
			errors[id] = "Required";
		} else if (!Number.isFinite(number)) {
			errors[id] = "Enter a number";
		} else if (field.kind === "int" && !Number.isInteger(number)) {
			errors[id] = "Enter a whole number";
		} else {
			throttle[field.key] = number;
		}
	}

	throttle.baselineExcludedTags = DAY_TAGS.filter((tag) => values[EXCLUDED_TAGS_ID].split(",").includes(tag));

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

	for (const field of weeklyTemplateFields) {
		const id = targetPath(field.key);
		const text = values[id].trim();
		const number = Number(text);
		if (text === "") {
			errors[id] = "Required";
		} else if (!Number.isInteger(number)) {
			errors[id] = "Enter a whole number";
		} else {
			targets[field.key] = number;
		}
	}

	const runClassification: RunClassificationSettings = { ...loaded.runClassification };
	for (const field of cadenceLockFields) {
		const id = cadenceLockPath(field.key);
		const text = values[id].trim();
		const number = Number(text);
		if (text === "") {
			errors[id] = "Required";
		} else if (!Number.isInteger(number)) {
			errors[id] = "Enter a whole number";
		} else {
			runClassification[field.key] = number;
		}
	}

	for (const field of z2ComplianceFields) {
		const id = z2Path(field.key);
		const text = values[id].trim();
		const number = Number(text);
		if (text === "") {
			errors[id] = "Required";
		} else if (!Number.isFinite(number)) {
			errors[id] = "Enter a number";
		} else if (field.kind === "int" && !Number.isInteger(number)) {
			errors[id] = "Enter a whole number";
		} else {
			runClassification[field.key] = number;
		}
	}

	return Object.keys(errors).length > 0 ? { errors } : { settings: { ...loaded, throttle, targets, runClassification } };
}

/** Splits a 400's `errors` into messages for known fields and rule, route, exercise and calendar-block fields (a leading `$.` stripped) and lines for everything else. */
export function splitProblem(error: ApiError, ruleCount = 0, routeCount = 0, strengthCount = 0, calendarCount = 0): { fields: FieldErrors; others: string[] } {
	const known = new Map(fieldIds.map((id) => [id.toLowerCase(), id]));
	const fields: FieldErrors = {};
	const others: string[] = [];
	for (const [key, messages] of Object.entries(error.errors ?? {})) {
		const bare = key.replace(/^\$\./, "");
		const id = known.get(bare.toLowerCase()) ?? matchRulePath(bare, ruleCount) ?? matchRoutePath(bare, routeCount) ?? matchStrengthPath(bare, strengthCount) ?? matchCalendarPath(bare, calendarCount) ?? undefined;
		if (id === undefined) {
			others.push(`${key}: ${messages.join(" ")}`);
		} else {
			fields[id] = messages.join(" ");
		}
	}

	return { fields, others };
}
