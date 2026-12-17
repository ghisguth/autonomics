import type { Tone } from "../../format/labels";

/** One series of a time-series chart; `color` picks `--chart-<color>`. */
export interface ChartSeries {
	readonly key: string;
	readonly label: string;
	readonly color: 1 | 2 | 3 | 4 | 5 | 6;
	/** `point` draws the measured days as dots only, for a sparse series. */
	readonly kind: "line" | "bar" | "point";
	/** A dashed line (`strokeDasharray`), for a threshold; the legend icon is dashed too. */
	readonly dashed?: boolean;
	/** A `line` draws a dot on every value, not only on a lone day, when the series is sparse (values on fewer than half of the days between its first and last reading); a daily line never has them. */
	readonly dots?: boolean;
	/** A `line` bridges days and gap rows without a value (`connectNulls`); a dot is drawn only where no other day has a value to join to. */
	readonly connect?: boolean;
	/** A `line` 1 px wide instead of 2, for measured readings under a trend. */
	readonly thin?: boolean;
	/** A `point` draws its dots muted, at the partial opacity: the readings are context while a trend line reads. */
	readonly muted?: boolean;
	/** Bars of one `stack` id sit on top of each other in series order; the first series is on the baseline. */
	readonly stack?: string;
}

/** One local day (`YYYY-MM-DD`) with a value per series key; `null` is a day without data. */
export interface ChartPoint {
	readonly date: string;
	readonly values: Readonly<Record<string, number | null>>;
	/** A short label when this point covers only part of its period (`clipped Aug 14–16 · 3d`); it is drawn muted and named in the tooltip and the table. */
	readonly partial?: string;
	/** The status of this point per series key (`hrv` is `Balanced`, `good`); a `point` series colours each dot by it and the tooltip, key and table name it. */
	readonly status?: Readonly<Record<string, ChartStatus>>;
}

/** What a status reads as: the token colour (`Tone`) and its text, which is never optional. */
export interface ChartStatus {
	readonly tone: Tone;
	readonly label: string;
}

/** A per-day band between two keys of `ChartPoint.values`, drawn as an area; a day missing either end breaks it. `key` names the band's own row key. */
export interface ChartRange {
	readonly key: string;
	readonly label: string;
	readonly low: string;
	readonly high: string;
	readonly tone: ChartBand["tone"];
}

/** A shaded span of days behind the series; `tone` picks the token (`good`, `bad`, `neutral`), never a colour by sign. */
export interface ChartBand {
	readonly from: string;
	readonly to: string;
	readonly tone: "good" | "bad" | "neutral";
	readonly label: string;
}

/**
 * A fixed reference on the y axis: a constant band between two values, or a dashed threshold line with its label drawn in the plot. A reference counts in the
 * y domain, is no legend entry and is listed for the screen reader.
 */
export type ChartReference = { readonly kind: "band"; readonly from: number; readonly to: number; readonly label: string; readonly tone: ChartBand["tone"] } | { readonly kind: "line"; readonly value: number; readonly label: string };

/** One marked day (`YYYY-MM-DD`); `label` says what the day is (`Illness, Fast`). */
export interface ChartMarker {
	readonly date: string;
	readonly label: string;
}

/** Marked days under one name (`Tagged day`): a thin dashed vertical line per day behind the series, the name in a key under the plot, the days listed for the screen reader. */
export interface ChartMarkers {
	readonly name: string;
	readonly days: readonly ChartMarker[];
}
