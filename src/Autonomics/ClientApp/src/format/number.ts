/** A number with a fixed count of decimals (one by default: enough to tell neighbouring 3-day means apart). */
export function formatDecimal(value: number, digits = 1): string {
	return value.toFixed(digits);
}

/** Milliseconds with their unit, `48.5 ms`. */
export function formatMs(value: number): string {
	return `${formatDecimal(value)} ms`;
}

/** Kilometres with their unit, `12.3 km`. */
export function formatKm(value: number, digits = 1): string {
	return `${formatDecimal(value, digits)} km`;
}

/** A change with an explicit sign (`+0.4`, `-1.3`); a change that rounds to zero is a plain `0.0`, never `-0.0`. */
export function formatSigned(value: number, digits = 1): string {
	const shown = Number(formatDecimal(value, digits));
	if (shown === 0) {
		return formatDecimal(0, digits);
	}

	const text = formatDecimal(value, digits);
	return shown > 0 ? `+${text}` : text;
}

/** A count or score as a whole number. */
export function formatWhole(value: number): string {
	return String(Math.round(value));
}

/** A count with its noun, `1 run` or `3 runs`. */
export function plural(count: number, one: string, many: string): string {
	return `${count} ${count === 1 ? one : many}`;
}
