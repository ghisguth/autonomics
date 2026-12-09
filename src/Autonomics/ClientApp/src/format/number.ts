/** A number with a fixed count of decimals (one by default: enough to tell neighbouring 3-day means apart). */
export function formatDecimal(value: number, digits = 1): string {
	return value.toFixed(digits);
}

/** Milliseconds with their unit, `48.5 ms`. */
export function formatMs(value: number): string {
	return `${formatDecimal(value)} ms`;
}
