import { ArrowLeftRight, CircleHelp, Turtle, TrendingDown, TrendingUp, type LucideIcon } from "lucide-react";
import type { RunComparisonVerdict, WorkoutType } from "../api/types";

export const workoutLabels: Record<WorkoutType, string> = {
	threshold: "Threshold",
	intervals: "Intervals",
	vo2max: "VO2 max",
	sprint: "Sprint",
	longZ2: "Long run Z2",
	baseRecovery: "Base / recovery",
	trail: "Trail",
	treadmill: "Treadmill",
	other: "Other",
};

export const verdicts: Record<RunComparisonVerdict, { label: string; tone: string; Icon: LucideIcon }> = {
	improving: { label: "Improving", tone: "text-good", Icon: TrendingUp },
	regressing: { label: "Regressing", tone: "text-bad", Icon: TrendingDown },
	mixed: { label: "Mixed signal", tone: "text-caution", Icon: ArrowLeftRight },
	easierAtSlowerPace: { label: "Easier at a slower pace", tone: "text-secondary", Icon: Turtle },
	insufficientData: { label: "Not enough data", tone: "text-muted", Icon: CircleHelp },
};

/** The id of a comparison group's section — the workout type plus, for a routed long run, its route and its position in the API order — the target of its strip pill. The position keeps two routes whose slugs collide ("Hills", "hills") from sharing an id. */
export function sectionId(workoutType: WorkoutType, route: string | null = null, index = 0): string {
	return route === null || route === "" ? `runs-${workoutType}` : `runs-${workoutType}-${slug(route)}-${index}`;
}

/** The route name as an id-safe fragment: lower-case letters and digits, every other run of characters one dash. */
function slug(route: string): string {
	return (
		route
			.toLowerCase()
			.replace(/[^a-z0-9]+/g, "-")
			.replace(/^-+|-+$/g, "") || "route"
	);
}
