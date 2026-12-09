import type { TooltipContentProps } from "recharts";
import { formatDecimal } from "../../format/number";
import { formatLocalDay } from "../../format/time";

/** The tooltip card: the exact local date and each series value with the unit. */
export function ChartTooltip({ active, payload, label, unit }: Partial<TooltipContentProps> & { unit: string }) {
	if (!active || !payload || payload.length === 0) {
		return null;
	}

	return (
		<div className="border-hairline bg-surface text-primary rounded-md border p-2 text-xs shadow-sm">
			<p className="font-medium">{formatLocalDay(String(label))}</p>
			{payload.map((entry) => (
				<p key={String(entry.dataKey)} className="tabular-nums" style={{ color: entry.color }}>
					{entry.name}: {typeof entry.value === "number" ? `${formatDecimal(entry.value)} ${unit}` : "—"}
				</p>
			))}
		</div>
	);
}
