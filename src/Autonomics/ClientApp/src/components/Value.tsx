const noData = "No data in this range";

/** A number, or `—` with a tooltip saying why there is none (`missing`). A real zero is shown as a zero. */
export function Value({ value, format, missing = noData }: { value: number | null; format: (value: number) => string; missing?: string }) {
	return value === null ? <span title={missing}>—</span> : <>{format(value)}</>;
}
