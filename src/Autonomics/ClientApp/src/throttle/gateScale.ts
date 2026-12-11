/** Positions on a gate bar, each 0 to 100 (percent of the bar's width); a mark without a number stays `null`. */
export interface GateScale {
	value: number;
	marks: (number | null)[];
}

/** Breathing room on each side, as a share of the span, so no mark sits on an edge of the bar. */
const PADDING = 0.15;

/** Where the value and each mark fall on a bar whose domain is the numbers present, padded; `null` without a value. */
export function gateScale(value: number | null, marks: readonly (number | null)[]): GateScale | null {
	if (value === null) {
		return null;
	}

	const present = [value, ...marks.filter((mark): mark is number => mark !== null)];
	const low = Math.min(...present);
	const high = Math.max(...present);
	const span = high - low;
	const pad = span > 0 ? span * PADDING : Math.max(Math.abs(low) * 0.1, 1);
	const start = low - pad;
	const width = span + 2 * pad;
	const position = (n: number) => ((n - start) / width) * 100;

	return { value: position(value), marks: marks.map((mark) => (mark === null ? null : position(mark))) };
}
