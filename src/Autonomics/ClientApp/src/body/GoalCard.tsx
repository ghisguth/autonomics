import { describeError } from "../api/client";
import type { BodyGoalDto, LeanMassStatus } from "../api/types";
import { StatusChip } from "../components/StatusChip";
import { Value } from "../components/Value";
import type { Tone } from "../format/labels";
import { formatKg, formatSignedKg } from "../format/number";
import { formatDayYear } from "../format/time";

/** The lean-status chip: one chip per verdict, its text always saying the status (never the tone alone). */
const leanChip: Readonly<Record<LeanMassStatus, { tone: Tone; label: string }>> = {
	belowFloor: { tone: "bad", label: "Below the floor" },
	nearFloor: { tone: "caution", label: "Near the floor" },
	losingLean: { tone: "caution", label: "Losing lean mass" },
	ok: { tone: "good", label: "Lean mass OK" },
	unknown: { tone: "neutral", label: "No data" },
};

/** The band clause of the weight line: how far the trend is out of the band, or `inside the band`; nothing when the position is unknown. */
function bandClause({ bandPosition, bandDistanceKg }: BodyGoalDto): string | null {
	if (bandPosition === "inBand") {
		return "inside the band";
	}

	if (bandPosition === "unknown" || bandDistanceKg === null) {
		return null;
	}

	return bandPosition === "above" ? `${formatKg(bandDistanceKg)} above the band` : `${formatKg(bandDistanceKg)} below the band`;
}

/** The floor clause of the fat-free line: how far the trend is out of the lean-mass floor; nothing when the margin is unknown. */
function floorClause(floorMarginKg: number | null): string | null {
	return floorMarginKg === null ? null : `${formatKg(Math.abs(floorMarginKg))} ${floorMarginKg >= 0 ? "above" : "below"} the floor`;
}

const formatRate = (value: number) => `${formatSignedKg(value)}/week`;

/** The Goal card: the smoothed weight against the saved band with its rate and ETA, the fat-free mass against the floor, and the lean-status chip; a failed read says so once. */
export function GoalCard({ goal, error }: { goal?: BodyGoalDto; error?: Error | null }) {
	if (goal === undefined) {
		return error ? (
			<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
				Goal unavailable: {describeError(error)}
			</p>
		) : null;
	}

	const band = bandClause(goal);
	const floor = floorClause(goal.floorMarginKg);
	const chip = goal.leanStatus === "unknown" && goal.targets.leanMassFloorKg === null ? { ...leanChip.unknown, label: "No floor saved" } : leanChip[goal.leanStatus];

	return (
		<div role="group" aria-label="Goal" className="border-hairline bg-surface rounded-lg border p-4 text-sm">
			<div className="flex flex-wrap items-center justify-between gap-2">
				<span className="text-secondary text-xs">Goal</span>
				<StatusChip tone={chip.tone}>{chip.label}</StatusChip>
			</div>
			<div className="mt-2 flex flex-wrap items-baseline gap-x-2">
				<span className="text-secondary">Weight</span>
				<span className="font-medium tabular-nums">
					<Value value={goal.weightTrendKg} format={formatKg} />
					{" ·"}
				</span>
				{band !== null && <span>{band} ·</span>}
				<span className="tabular-nums">
					trend <Value value={goal.weightRateKgPerWeek} format={formatRate} />
					{goal.bandEta !== null && " ·"}
				</span>
				{goal.bandEta !== null && <span>reaching the band by {formatDayYear(goal.bandEta)}</span>}
			</div>
			<div className="mt-1 flex flex-wrap items-baseline gap-x-2">
				<span className="text-secondary">Fat-free</span>
				<span className="font-medium tabular-nums">
					<Value value={goal.fatFreeTrendKg} format={formatKg} />
				</span>
				{floor !== null && <span>{floor}</span>}
			</div>
		</div>
	);
}
