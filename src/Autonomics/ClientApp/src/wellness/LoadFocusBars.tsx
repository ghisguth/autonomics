import type { DailyWellnessDto } from "../api/types";
import { loadFocusScale } from "../dashboard/snapshot";
import { loadBalanceFeedbackLabel } from "../format/labels";
import { formatWhole } from "../format/number";
import { formatLocalDay } from "../format/time";
import { loadCategories } from "./loadCategories";

interface Row {
	readonly label: string;
	readonly value: number;
	readonly min: number;
	readonly max: number;
	readonly fill: string;
}

interface FocusSummary {
	readonly date: string;
	readonly feedback: string;
	readonly rows: Row[];
}

/** The three load rows, date, and feedback of the latest day that has a load focus, or `null` when that day lacks any value or target. */
function rowsOf(days: readonly DailyWellnessDto[]): FocusSummary | null {
	const latest = days.filter((day) => day.loadBalanceFeedback !== null).reduce<DailyWellnessDto | null>((best, day) => (best === null || day.date > best.date ? day : best), null);
	if (latest === null || latest.loadBalanceFeedback === null) {
		return null;
	}

	const candidates = loadCategories.map((c) => ({ label: c.label, value: latest[c.value], min: latest[c.min], max: latest[c.max], fill: c.fill }));
	const rows = candidates.flatMap((row) => (row.value === null || row.min === null || row.max === null ? [] : [{ ...row, value: row.value, min: row.min, max: row.max }]));
	return rows.length === candidates.length ? { date: latest.date, feedback: latest.loadBalanceFeedback, rows } : null;
}

/** One load-focus category row: label, track and value sit on one line, stacking only inside a container narrower than 12rem. */
export function LoadFocusRow({ label, value, target, scale, fill }: { readonly label: string; readonly value: number; readonly target: { readonly min: number; readonly max: number } | null; readonly scale: number; readonly fill: string }) {
	const percent = (n: number) => `${(n / scale) * 100}%`;
	const targetLabel = target === null ? "no target" : `target ${formatWhole(target.min)} to ${formatWhole(target.max)}`;
	return (
		<div role="img" aria-label={`${label} ${formatWhole(value)}, ${targetLabel}`} className="flex items-center gap-2 text-xs @max-[12rem]:flex-col @max-[12rem]:items-stretch @max-[12rem]:gap-0.5">
			<span aria-hidden className="text-secondary w-20 shrink-0 @max-[12rem]:w-auto">
				{label}
			</span>
			<span aria-hidden data-track className="bg-hairline relative h-3 min-w-0 flex-1 rounded-sm @max-[12rem]:flex-none">
				<span data-fill className={`${fill} absolute inset-y-0 left-0 rounded-sm`} style={{ width: percent(value) }} />
				{target === null ? null : <span data-target className="border-muted absolute -inset-y-0.5 rounded-sm border border-dashed" style={{ left: percent(target.min), width: percent(target.max - target.min) }} />}
			</span>
			<span aria-hidden className="text-secondary w-8 shrink-0 text-right whitespace-nowrap tabular-nums @max-[12rem]:w-auto">
				{formatWhole(value)}
			</span>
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

/** A full-width summary card of the latest day's load balance: header and feedback label beside the three category rows and optimal-range legend in a two-column grid from `md`. Not drawn without a full day. */
export function LoadFocusBars({ days }: { days: readonly DailyWellnessDto[] }) {
	const focus = rowsOf(days);
	if (focus === null) {
		return null;
	}

	const scale = loadFocusScale(focus.rows.map((row) => ({ value: row.value, targetMax: row.max })));
	return (
		<section aria-label="Load focus" className="border-hairline bg-surface grid w-full gap-4 rounded-lg border p-4 md:grid-cols-[minmax(0,1fr)_minmax(0,2fr)] md:items-center md:gap-8">
			<div className="flex flex-col gap-0.5">
				<div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-0.5 md:flex-col md:items-start">
					<h3 className="text-sm font-medium">Load focus</h3>
					<p className="text-secondary text-sm tabular-nums">{formatLocalDay(focus.date)}</p>
				</div>
				<p className="text-base font-semibold md:mt-1 md:text-lg">{loadBalanceFeedbackLabel(focus.feedback)}</p>
			</div>
			<div className="@container flex flex-col gap-2">
				{focus.rows.map((row) => (
					<LoadFocusRow key={row.label} label={row.label} value={row.value} target={{ min: row.min, max: row.max }} scale={scale} fill={row.fill} />
				))}
				<OptimalRangeLegend />
			</div>
		</section>
	);
}
