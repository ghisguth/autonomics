import { round } from "./random";

/** The mean of the values, rounded to `digits`; `null` when there is none. */
export function mean(values: readonly (number | null)[], digits = 1): number | null {
	const present = values.filter((value): value is number => value !== null);
	return present.length === 0 ? null : round(present.reduce((total, value) => total + value, 0) / present.length, digits);
}

/** The sum of the values, rounded to `digits`; `null` when none is present. */
export function sum(values: readonly (number | null)[], digits = 1): number | null {
	const present = values.filter((value): value is number => value !== null);
	return present.length === 0
		? null
		: round(
				present.reduce((total, value) => total + value, 0),
				digits,
			);
}
