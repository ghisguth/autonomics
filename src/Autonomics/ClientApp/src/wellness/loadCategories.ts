import type { DailyWellnessDto } from "../api/types";
import type { ChartSeries } from "../components/charts/types";

/** A `daily_wellness` column key the load categories read (the families' `WellnessKey` exclusion, stated here to keep the import one-way). */
type LoadKey = Exclude<keyof DailyWellnessDto, "date">;

/** Garmin Connect's load focus categories in its order, top to bottom, each with its chart colour. */
export const loadCategories = [
	{ id: "anaerobic", label: "Anaerobic", short: "Anaer", color: 4, fill: "bg-chart-4", value: "loadAnaerobic", min: "loadAnaerobicTargetMin", max: "loadAnaerobicTargetMax" },
	{ id: "highAerobic", label: "High aerobic", short: "High aer", color: 3, fill: "bg-chart-3", value: "loadAerobicHigh", min: "loadAerobicHighTargetMin", max: "loadAerobicHighTargetMax" },
	{ id: "lowAerobic", label: "Low aerobic", short: "Low aer", color: 2, fill: "bg-chart-2", value: "loadAerobicLow", min: "loadAerobicLowTargetMin", max: "loadAerobicLowTargetMax" },
] as const satisfies readonly { id: string; label: string; short: string; color: ChartSeries["color"]; fill: string; value: LoadKey; min: LoadKey; max: LoadKey }[];
