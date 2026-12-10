const MS_PER_DAY = 86_400_000;

/** A `YYYY-MM-DD` local day as a whole day count since 1970-01-01, read from its parts so the browser's zone never shifts it. */
export function dayNumber(day: string): number {
	const [year, month, date] = day.split("-").map(Number);
	return Date.UTC(year, month - 1, date) / MS_PER_DAY;
}

/** The `YYYY-MM-DD` day of a whole day count from `dayNumber`. */
export function dayString(day: number): string {
	return new Date(day * MS_PER_DAY).toISOString().slice(0, 10);
}
