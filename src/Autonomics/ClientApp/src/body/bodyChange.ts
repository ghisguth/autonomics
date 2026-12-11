import type { BodyMeasurementDto } from "../api/types";
import type { BodyKey } from "./bodyFamilies";

/** The latest value of a metric over a range and how far it moved since the first reading that has one. */
export interface BodyChange {
	readonly latest: number;
	readonly latestDate: string;
	/** `latest` minus the first value; `null` when only one reading has a value. */
	readonly change: number | null;
	readonly startDate: string;
}

/** The change of one metric over `readings` in API order (`measuredLocal`, `seq`): the last reading with a value against the earliest one with a value; `null` when none has a value. */
export function changeOver(readings: readonly BodyMeasurementDto[], key: BodyKey): BodyChange | null {
	const measured = readings.filter((reading) => reading[key] !== null);
	const first = measured.at(0);
	const last = measured.at(-1);
	if (first === undefined || last === undefined) {
		return null;
	}

	const latest = last[key] as number;
	return { latest, latestDate: last.date, change: measured.length === 1 ? null : latest - (first[key] as number), startDate: first.date };
}
