import type { TooltipContentProps } from "recharts";
import { formatDecimal } from "../../format/number";
import { formatLocalDay } from "../../format/time";
import type { ChartStatus } from "./types";
import { decimalsOf } from "./units";

/** A number as `12.3 km`, a `[low, high]` range as `52–60 ms`, anything else a dash. */
function valueText(value: unknown, unit: string): string {
	if (typeof value === "number") {
		return `${formatDecimal(value, decimalsOf(unit))} ${unit}`;
	}

	return Array.isArray(value) && value.length === 2 && value.every((end) => typeof end === "number") ? `${formatDecimal(value[0] as number, decimalsOf(unit))}–${formatDecimal(value[1] as number, decimalsOf(unit))} ${unit}` : "—";
}

/** The tooltip card: the exact local date and each series value with the unit. */
export function ChartTooltip({ active, payload, unit }: Partial<TooltipContentProps> & { unit: string }) {
	const row = payload?.[0]?.payload as { date?: string; partial?: string; gap?: boolean; status?: Readonly<Record<string, ChartStatus>> } | undefined;
	if (!active || !payload || row?.date === undefined || row.gap === true) {
		return null;
	}

	return (
		<div className="border-hairline bg-surface text-primary rounded-md border p-2 text-xs shadow-sm">
			<p className="font-medium">{formatLocalDay(row.date)}</p>
			{row.partial !== undefined && <p className="text-muted">{row.partial}</p>}
			{payload.map((entry) => (
				<p key={String(entry.dataKey)} className="tabular-nums" style={{ color: Array.isArray(entry.value) ? "var(--text-secondary)" : entry.color }}>
					{entry.name}: {valueText(entry.value, unit)}
					{row.status?.[String(entry.dataKey)] !== undefined && ` · ${row.status[String(entry.dataKey)].label}`}
				</p>
			))}
		</div>
	);
}
