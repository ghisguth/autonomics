import type { DailyWellnessDto } from "../api/types";
import { formatWhole } from "../format/number";

interface Row {
	readonly label: string;
	readonly value: number;
	readonly min: number;
	readonly max: number;
}

/** The scale ends 10 % above the largest number, so no fill or target touches the end of the track. */
const HEADROOM = 1.1;

/** The three load rows of the latest day that has a load focus, or `null` when that day lacks any value or target. */
function rowsOf(days: readonly DailyWellnessDto[]): Row[] | null {
	const latest = days.filter((day) => day.loadBalanceFeedback !== null).reduce<DailyWellnessDto | null>((best, day) => (best === null || day.date > best.date ? day : best), null);
	if (latest === null) {
		return null;
	}

	const candidates = [
		{ label: "Aerobic low", value: latest.loadAerobicLow, min: latest.loadAerobicLowTargetMin, max: latest.loadAerobicLowTargetMax },
		{ label: "Aerobic high", value: latest.loadAerobicHigh, min: latest.loadAerobicHighTargetMin, max: latest.loadAerobicHighTargetMax },
		{ label: "Anaerobic", value: latest.loadAnaerobic, min: latest.loadAnaerobicTargetMin, max: latest.loadAnaerobicTargetMax },
	];
	const rows = candidates.flatMap((row) => (row.value === null || row.min === null || row.max === null ? [] : [{ ...row, value: row.value, min: row.min, max: row.max }]));
	return rows.length === candidates.length ? rows : null;
}

/** A small summary of the load balance: per row a track, the value as a fill (good inside Garmin's target, caution outside) and the target as a dashed outline. Not drawn without a full day. */
export function LoadFocusBars({ days }: { days: readonly DailyWellnessDto[] }) {
	const rows = rowsOf(days);
	if (rows === null) {
		return null;
	}

	const scale = HEADROOM * Math.max(...rows.flatMap((row) => [row.value, row.max]));
	const percent = (value: number) => `${(value / scale) * 100}%`;
	return (
		<div className="flex w-full flex-col gap-1.5 text-xs sm:w-72">
			{rows.map((row) => (
				<div key={row.label} role="img" aria-label={`${row.label} ${formatWhole(row.value)}, target ${formatWhole(row.min)} to ${formatWhole(row.max)}`} className="flex items-center gap-2">
					<span aria-hidden className="text-secondary w-20 shrink-0">
						{row.label}
					</span>
					<span aria-hidden className="bg-hairline relative h-3 flex-1 rounded-sm">
						<span data-fill className={`${row.value >= row.min && row.value <= row.max ? "bg-good" : "bg-caution"} absolute inset-y-0 left-0 rounded-sm`} style={{ width: percent(row.value) }} />
						<span data-target className="border-muted absolute -inset-y-0.5 rounded-sm border border-dashed" style={{ left: percent(row.min), width: percent(row.max - row.min) }} />
					</span>
					<span aria-hidden className="text-secondary w-9 shrink-0 text-right tabular-nums">
						{formatWhole(row.value)}
					</span>
				</div>
			))}
		</div>
	);
}
