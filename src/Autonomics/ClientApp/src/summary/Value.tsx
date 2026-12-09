const noData = "No data in this range";

/** A number, or `—` with a tooltip saying why there is none. A real zero is shown as a zero. */
export function Value({ value, format }: { value: number | null; format: (value: number) => string }) {
	return value === null ? <span title={noData}>—</span> : <>{format(value)}</>;
}
