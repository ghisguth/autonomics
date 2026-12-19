import type { DailyWellnessDto } from "../api/types";
import { formatWhole } from "../format/number";
import { loadCategories } from "./loadCategories";

interface Row {
	readonly label: string;
	readonly value: number;
	readonly min: number;
	readonly max: number;
	readonly fill: string;
}

/** The scale ends 10 % above the largest number, so no fill or target touches the end of the track. */
const HEADROOM = 1.1;

/** The three load rows of the latest day that has a load focus, or `null` when that day lacks any value or target. */
function rowsOf(days: readonly DailyWellnessDto[]): Row[] | null {
	const latest = days.filter((day) => day.loadBalanceFeedback !== null).reduce<DailyWellnessDto | null>((best, day) => (best === null || day.date > best.date ? day : best), null);
	if (latest === null) {
		return null;
	}

	const candidates = loadCategories.map((c) => ({ label: c.label, value: latest[c.value], min: latest[c.min], max: latest[c.max], fill: c.fill }));
	const rows = candidates.flatMap((row) => (row.value === null || row.min === null || row.max === null ? [] : [{ ...row, value: row.value, min: row.min, max: row.max }]));
	return rows.length === candidates.length ? rows : null;
}

/** One load-focus category row: the label sits above a full-width track paired with its tabular, right-aligned value. */
export function LoadFocusRow({ label, value, target, scale, fill }: { readonly label: string; readonly value: number; readonly target: { readonly min: number; readonly max: number } | null; readonly scale: number; readonly fill: string }) {
	const percent = (n: number) => `${(n / scale) * 100}%`;
	const targetLabel = target === null ? "no target" : `target ${formatWhole(target.min)} to ${formatWhole(target.max)}`;
	return (
		<div role="img" aria-label={`${label} ${formatWhole(value)}, ${targetLabel}`} className="flex flex-col gap-0.5 text-xs">
			<span aria-hidden className="text-secondary">
				{label}
			</span>
			<div aria-hidden className="flex items-center gap-2">
				<span data-track className="bg-hairline relative h-3 min-w-0 flex-1 rounded-sm">
					<span data-fill className={`${fill} absolute inset-y-0 left-0 rounded-sm`} style={{ width: percent(value) }} />
					{target === null ? null : <span data-target className="border-muted absolute -inset-y-0.5 rounded-sm border border-dashed" style={{ left: percent(target.min), width: percent(target.max - target.min) }} />}
				</span>
				<span className="text-secondary w-9 shrink-0 text-right whitespace-nowrap tabular-nums">{formatWhole(value)}</span>
			</div>
		</div>
	);
}

/** Compact legend matching the dashed optimal-range outline on each load-focus track. */
export function OptimalRangeLegend() {
	return (
		<div className="text-muted flex items-center gap-1.5 text-xs">
			<span aria-hidden className="border-muted inline-block h-2.5 w-3.5 rounded-sm border border-dashed" />
			<span>Optimal range</span>
		</div>
	);
}

/** A small summary of the load balance: per row a label above a full-width track, the value as a fill in the category's colour and the target as a dashed outline. Not drawn without a full day. */
export function LoadFocusBars({ days }: { days: readonly DailyWellnessDto[] }) {
	const rows = rowsOf(days);
	if (rows === null) {
		return null;
	}

	const scale = HEADROOM * Math.max(...rows.flatMap((row) => [row.value, row.max]));
	return (
		<div className="flex w-full flex-col gap-2 text-xs">
			{rows.map((row) => (
				<LoadFocusRow key={row.label} label={row.label} value={row.value} target={{ min: row.min, max: row.max }} scale={scale} fill={row.fill} />
			))}
			<OptimalRangeLegend />
		</div>
	);
}
