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

/** The id of a workout type's section, the target of its strip pill. */
export function sectionId(workoutType: WorkoutType): string {
	return `runs-${workoutType}`;
}
