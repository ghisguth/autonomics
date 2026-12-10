import { ApiError } from "../api/client";
import { HR_ZONE_METHODS, type HrZoneMethod, type NewHrZoneProfile } from "../api/types";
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
