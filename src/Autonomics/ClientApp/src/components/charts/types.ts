/** One series of a time-series chart; `color` picks `--chart-<color>`. */
export interface ChartSeries {
	readonly key: string;
	readonly label: string;
	readonly color: 1 | 2 | 3 | 4 | 5 | 6;
	/** `point` draws the measured days as dots only, for a sparse series. */
	readonly kind: "line" | "bar" | "point";
}

/** One local day (`YYYY-MM-DD`) with a value per series key; `null` is a day without data. */
export interface ChartPoint {
	readonly date: string;
	readonly values: Readonly<Record<string, number | null>>;
	/** A short label when this point covers only part of its period (`clipped Aug 14–16 · 3d`); it is drawn muted and named in the tooltip and the table. */
	readonly partial?: string;
}

/** A shaded span of days behind the series; `tone` picks the token (`good`, `bad`, `neutral`), never a colour by sign. */
export interface ChartBand {
	readonly from: string;
	readonly to: string;
	readonly tone: "good" | "bad" | "neutral";
	readonly label: string;
}
