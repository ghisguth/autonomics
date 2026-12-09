/** One series of a time-series chart; `color` picks `--chart-<color>`. */
export interface ChartSeries {
	readonly key: string;
	readonly label: string;
	readonly color: 1 | 2 | 3 | 4 | 5 | 6;
	readonly kind: "line" | "bar";
}

/** One local day (`YYYY-MM-DD`) with a value per series key; `null` is a day without data. */
export interface ChartPoint {
	readonly date: string;
	readonly values: Readonly<Record<string, number | null>>;
}
