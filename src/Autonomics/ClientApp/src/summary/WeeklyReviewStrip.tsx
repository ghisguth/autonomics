import type { WeeklyRollupDto } from "../api/types";
import { Value } from "../components/Value";
import { formatDecimal, formatKg, formatKm, formatMs, formatSigned, formatSignedKg, formatWhole, plural } from "../format/number";
import { formatDurationHm, formatShortDay, formatSignedDuration } from "../format/time";
import { isEmpty } from "./weeklyCharts";

/** The full weeks before the latest complete week the mean is taken over: the baseline M4.38 calls B, W never in it. */
const BASELINE_WEEKS = 4;

interface WeeklyReview {
	readonly latest: WeeklyRollupDto;
	readonly prior: WeeklyRollupDto;
	/** The up to BASELINE_WEEKS full weeks right before `latest`, never including it. */
	readonly baseline: readonly WeeklyRollupDto[];
	/** The clipped week after `latest`, when the range ends mid-week and that week holds data. */
	readonly weekToDate: WeeklyRollupDto | null;
	/** What the baseline is called under the mean: the real count, never a bare "4-week" when fewer weeks exist. */
	readonly meanLabel: string;
}

/**
 * The comparison window of the strip, all derived from the API's ordered weeks (no date of today): the latest complete
 * non-empty week W, the full week before it, the up to four full weeks before W, and a clipped week to date. Empty
 * weeks are skipped; null when the range holds fewer than two full non-empty weeks.
 */
function weeklyReview(weeks: readonly WeeklyRollupDto[]): WeeklyReview | null {
	const full = weeks.filter((w) => w.days === 7 && !isEmpty(w));
	if (full.length < 2) {
		return null;
	}

	const baseline = full.slice(-(BASELINE_WEEKS + 1), -1);
	const last = weeks.at(-1);
	return {
		latest: full[full.length - 1],
		prior: full[full.length - 2],
		baseline,
		weekToDate: last !== undefined && last.days < 7 && !isEmpty(last) ? last : null,
		meanLabel: baseline.length === BASELINE_WEEKS ? "4-week mean" : `mean of the ${plural(baseline.length, "week", "weeks")} before`,
	};
}

/** The nightly sleep of a week: its stored weekly sum over the days that have data; null when no day has data. */
function nightlySleepS(week: WeeklyRollupDto): number | null {
	const { sleepS } = week.wellness;
	return sleepS !== null && week.daysWithData > 0 ? sleepS / week.daysWithData : null;
}

/** The mean of the values that exist; null when none does. */
function meanOf(values: readonly (number | null)[]): number | null {
	const present = values.filter((value): value is number => value !== null);
	return present.length === 0 ? null : present.reduce((sum, value) => sum + value, 0) / present.length;
}

interface Metric {
	readonly name: string;
	readonly value: number | null;
	readonly format: (value: number) => string;
	readonly change: number | null;
	readonly changeFormat: (change: number) => string;
	readonly mean: number | null;
	readonly meanFormat: (value: number) => string;
}

/** The six rows of the strip: W's value, its change against the prior full week, and the baseline mean. */
function metrics({ latest, prior, baseline }: WeeklyReview): Metric[] {
	const hrvChange = latest.wellness.hrvLastNightMs !== null && prior.wellness.hrvLastNightMs !== null ? latest.wellness.hrvLastNightMs - prior.wellness.hrvLastNightMs : null;
	const sleep = nightlySleepS(latest);
	const priorSleep = nightlySleepS(prior);
	const sleepChange = sleep !== null && priorSleep !== null ? sleep - priorSleep : null;
	const weightChange = latest.body.weightKg !== null && prior.body.weightKg !== null ? latest.body.weightKg - prior.body.weightKg : null;
	return [
		{
			name: "Total load",
			value: latest.training.totalLoad,
			format: formatDecimal,
			change: latest.training.totalLoad - prior.training.totalLoad,
			changeFormat: formatSigned,
			mean: meanOf(baseline.map((w) => w.training.totalLoad)),
			meanFormat: formatDecimal,
		},
		{
			name: "Run",
			value: latest.training.runDistanceKm,
			format: formatKm,
			change: latest.training.runDistanceKm - prior.training.runDistanceKm,
			changeFormat: (change) => `${formatSigned(change)} km`,
			mean: meanOf(baseline.map((w) => w.training.runDistanceKm)),
			meanFormat: formatKm,
		},
		{
			name: "Strength",
			value: latest.training.strengthSessions,
			format: formatWhole,
			change: latest.training.strengthSessions - prior.training.strengthSessions,
			changeFormat: (change) => formatSigned(change, 0),
			mean: meanOf(baseline.map((w) => w.training.strengthSessions)),
			meanFormat: (mean) => formatDecimal(mean, 1),
		},
		{ name: "HRV", value: latest.wellness.hrvLastNightMs, format: formatMs, change: hrvChange, changeFormat: (change) => `${formatSigned(change)} ms`, mean: meanOf(baseline.map((w) => w.wellness.hrvLastNightMs)), meanFormat: formatMs },
		{ name: "Sleep", value: sleep, format: formatDurationHm, change: sleepChange, changeFormat: formatSignedDuration, mean: meanOf(baseline.map(nightlySleepS)), meanFormat: formatDurationHm },
		{ name: "Weight", value: latest.body.weightKg, format: formatKg, change: weightChange, changeFormat: formatSignedKg, mean: meanOf(baseline.map((w) => w.body.weightKg)), meanFormat: formatKg },
	];
}

function Tile({ metric, meanLabel }: { metric: Metric; meanLabel: string }) {
	return (
		<div role="group" aria-label={metric.name} className="border-hairline bg-surface-muted rounded-lg border p-2 sm:p-3">
			<h3 className="text-muted text-xs">{metric.name}</h3>
			<p className="mt-1 text-base font-semibold tabular-nums sm:text-lg">
				<Value value={metric.value} format={metric.format} />
				{metric.change !== null && <span className="text-secondary ml-1 text-xs font-medium">{metric.changeFormat(metric.change)}</span>}
			</p>
			<p className="text-muted mt-1 text-xs tabular-nums">
				{meanLabel}: <Value value={metric.mean} format={metric.meanFormat} />
			</p>
		</div>
	);
}

/** The weekly review: the latest complete week against the prior full week and the baseline mean, plus a clipped week to date. */
export function WeeklyReviewStrip({ weeks }: { weeks: readonly WeeklyRollupDto[] }) {
	const review = weeklyReview(weeks);
	return (
		<div role="group" aria-labelledby="weekly-review" className="border-hairline bg-surface rounded-lg border p-3 sm:p-4">
			<div className="flex items-baseline justify-between gap-2">
				<h2 id="weekly-review" className="text-muted text-xs font-medium tracking-wide uppercase">
					Weekly review
				</h2>
				{review !== null && <p className="text-muted text-xs tabular-nums">week of {formatShortDay(review.latest.weekStart)}</p>}
			</div>
			{review === null ? (
				<p className="text-muted mt-2 text-sm">Nothing to compare yet: fewer than two full weeks in this range.</p>
			) : (
				<>
					<div className="mt-2 grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-6">
						{metrics(review).map((metric) => (
							<Tile key={metric.name} metric={metric} meanLabel={review.meanLabel} />
						))}
					</div>
					{review.weekToDate !== null && (
						<p className="text-muted mt-2 text-xs tabular-nums">
							{`week to date: ${formatDecimal(review.weekToDate.training.totalLoad)} load · ${plural(review.weekToDate.training.runSessions, "run", "runs")} · ${review.weekToDate.days}d`}
						</p>
					)}
				</>
			)}
		</div>
	);
}
