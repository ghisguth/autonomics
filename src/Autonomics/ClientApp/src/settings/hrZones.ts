import { ApiError, type ReprocessRange } from "../api/client";
import { HR_ZONE_METHODS, type HrZoneMethod, type HrZoneProfileDto, type NewHrZoneProfile } from "../api/types";
import { addDays } from "../dateRange/range";
import type { FieldErrors } from "./form";

export type HrZoneFieldId = "validFrom" | "method" | "maxHrBpm" | "restingHrBpm" | "z1Floor" | "z2Floor" | "z3Floor" | "z4Floor" | "z5Floor" | "note";

/** The text in each input of the append form. */
export type HrZoneValues = Record<HrZoneFieldId, string>;

export const floorIds = ["z1Floor", "z2Floor", "z3Floor", "z4Floor", "z5Floor"] as const;

export const emptyHrZoneValues: HrZoneValues = { validFrom: "", method: HR_ZONE_METHODS[0], maxHrBpm: "", restingHrBpm: "", z1Floor: "", z2Floor: "", z3Floor: "", z4Floor: "", z5Floor: "", note: "" };

export const methodLabels: Record<HrZoneMethod, string> = { percentMax: "Percent of max HR", hrr: "Heart rate reserve", garmin: "Garmin zones" };

const fieldIds = Object.keys(emptyHrZoneValues) as HrZoneFieldId[];

/** The POST body, or the fields that are not numbers. Blank floors are null; whether they are allowed is the server's to judge. */
export function toNewProfile(values: HrZoneValues): { profile: NewHrZoneProfile } | { errors: FieldErrors } {
	const errors: FieldErrors = {};
	if (values.validFrom === "") {
		errors.validFrom = "Required";
	}

	const whole = (id: HrZoneFieldId, required: boolean): number | null => {
		const text = values[id].trim();
		if (text === "") {
			if (required) {
				errors[id] = "Required";
			}

			return null;
		}

		const number = Number(text);
		if (!Number.isInteger(number)) {
			errors[id] = "Enter a whole number";
			return null;
		}

		return number;
	};

	const maxHrBpm = whole("maxHrBpm", true);
	const restingHrBpm = whole("restingHrBpm", true);
	const [z1Floor, z2Floor, z3Floor, z4Floor, z5Floor] = floorIds.map((id) => whole(id, false));
	if (Object.keys(errors).length > 0 || maxHrBpm === null || restingHrBpm === null) {
		return { errors };
	}

	const note = values.note.trim();
	return { profile: { validFrom: values.validFrom, method: values.method as HrZoneMethod, maxHrBpm, restingHrBpm, z1Floor, z2Floor, z3Floor, z4Floor, z5Floor, note: note === "" ? null : note } };
}

/** A 400's field errors (a leading `$.` stripped) and the lines for keys the form has no input for. */
export function splitHrZoneProblem(error: ApiError): { fields: FieldErrors; others: string[] } {
	const known = new Map(fieldIds.map((id) => [id.toLowerCase(), id]));
	const fields: FieldErrors = {};
	const others: string[] = [];
	for (const [key, messages] of Object.entries(error.errors ?? {})) {
		const id = known.get(key.replace(/^\$\./, "").toLowerCase());
		if (id === undefined) {
			others.push(`${key}: ${messages.join(" ")}`);
		} else {
			fields[id] = messages.join(" ");
		}
	}

	return { fields, others };
}

/** The form text for a stored profile: the inverse of {@link toNewProfile}; a null note is blank. */
export function toValues(profile: HrZoneProfileDto): HrZoneValues {
	return {
		validFrom: profile.validFrom,
		method: profile.method,
		maxHrBpm: String(profile.maxHrBpm),
		restingHrBpm: String(profile.restingHrBpm),
		z1Floor: String(profile.z1Floor),
		z2Floor: String(profile.z2Floor),
		z3Floor: String(profile.z3Floor),
		z4Floor: String(profile.z4Floor),
		z5Floor: String(profile.z5Floor),
		note: profile.note ?? "",
	};
}

/**
 * The activity days a saved profile governs: its `validFrom` up to the day before the next profile, open-ended when it is the newest.
 * `profiles` may or may not contain the saved date; that date is never its own successor. Calendar arithmetic only.
 */
export function affectedRange(profiles: readonly { validFrom: string }[], validFrom: string): ReprocessRange {
	const later = profiles.map((profile) => profile.validFrom).filter((date) => date > validFrom);
	if (later.length === 0) {
		return { from: validFrom, to: null };
	}

	return {
		from: validFrom,
		to: addDays(
			later.reduce((a, b) => (a < b ? a : b)),
			-1,
		),
	};
}

/** The finished reprocess line's range: `from 2026-06-01 to 2026-08-31` or `from 2026-06-01 onward`. */
export function describeRange(range: ReprocessRange): string {
	return range.to === null ? `from ${range.from} onward` : `from ${range.from} to ${range.to}`;
}
