import { useId } from "react";
import type { WeeklyReviewDto, WeeklyReviewMetric, WeeklyReviewMetricDto, WeeklyRollupDto } from "../api/types";
import { Value } from "../components/Value";
import { formatDecimal, formatKg, formatKm, formatMs, formatSigned, formatSignedKg, formatWhole, plural } from "../format/number";
import { formatDurationHm, formatShortDay, formatSignedDuration } from "../format/time";
import { isEmpty } from "./weeklyCharts";

/** How each review metric is printed: its label, its value, its change and the baseline mean. */
const FORMATS: Record<WeeklyReviewMetric, { label: string; value: (value: number) => string; change: (change: number) => string; mean: (value: number) => string }> = {
	totalLoad: { label: "Total load", value: formatDecimal, change: formatSigned, mean: formatDecimal },
	runDistanceKm: { label: "Run", value: formatKm, change: (change) => `${formatSigned(change)} km`, mean: formatKm },
	strengthSessions: { label: "Strength", value: formatWhole, change: (change) => formatSigned(change, 0), mean: (value) => formatDecimal(value, 1) },
	hrvLastNightMs: { label: "HRV", value: formatMs, change: (change) => `${formatSigned(change)} ms`, mean: formatMs },
	sleepS: { label: "Sleep", value: formatDurationHm, change: formatSignedDuration, mean: formatDurationHm },
	weightKg: { label: "Weight", value: formatKg, change: formatSignedKg, mean: formatKg },
};

function Tile({ metric, meanLabel }: { metric: WeeklyReviewMetricDto; meanLabel: string }) {
	const format = FORMATS[metric.metric];
	return (
		<div role="group" aria-label={format.label} className="border-hairline bg-surface-muted rounded-lg border p-2 sm:p-3">
			<h3 className="text-muted text-xs">{format.label}</h3>
			<p className="mt-1 text-base font-semibold tabular-nums sm:text-lg">
				<Value value={metric.value} format={format.value} />
				{metric.change !== null && <span className="text-secondary ml-1 text-xs font-medium">{format.change(metric.change)}</span>}
			</p>
			<p className="text-muted mt-1 text-xs tabular-nums">
				{meanLabel}: <Value value={metric.mean} format={format.mean} />
			</p>
		</div>
	);
}

/** The weekly review: the API's review — the latest complete week against the prior full week and the baseline mean — plus a clipped week to date derived from the weeks. */
export function WeeklyReviewStrip({ weeks, review }: { weeks: readonly WeeklyRollupDto[]; review: WeeklyReviewDto | null }) {
	const headingId = useId();
	const last = weeks.at(-1);
	const weekToDate = last !== undefined && last.days < 7 && !isEmpty(last) ? last : null;
	return (
		<div role="group" aria-labelledby={headingId} className="border-hairline bg-surface rounded-lg border p-3 sm:p-4">
			<div className="flex items-baseline justify-between gap-2">
				<h2 id={headingId} className="text-muted text-xs font-medium tracking-wide uppercase">
					Weekly review
				</h2>
				{review !== null && <p className="text-muted text-xs tabular-nums">week of {formatShortDay(review.weekStart)}</p>}
			</div>
			{review === null ? (
				<p className="text-muted mt-2 text-sm">Nothing to compare yet: fewer than two full weeks in this range.</p>
			) : (
				<>
					<div className="mt-2 grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-6">
						{review.metrics.map((metric) => (
							<Tile key={metric.metric} metric={metric} meanLabel={review.baselineWeeks === 4 ? "4-week mean" : `mean of the ${plural(review.baselineWeeks, "week", "weeks")} before`} />
						))}
					</div>
					{weekToDate !== null && (
						<p className="text-muted mt-2 text-xs tabular-nums">{`week to date: ${formatDecimal(weekToDate.training.totalLoad)} load · ${plural(weekToDate.training.runSessions, "run", "runs")} · ${weekToDate.days}d`}</p>
					)}
				</>
			)}
		</div>
	);
}
