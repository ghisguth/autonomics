import { useQuery } from "@tanstack/react-query";
import { describeError } from "../api/client";
import { summaryQuery, weeklyQuery } from "../api/queries";
import { useDateRange } from "../dateRange/useDateRange";
import { SummaryCardsView } from "./SummaryCardsView";
import { WeeklyDigest } from "./WeeklyDigest";
import { WeeklyReviewStrip } from "./WeeklyReviewStrip";
import { WeeklyRollupsView } from "./WeeklyRollupsView";

/** The executive summary and the weekly rollups for the date range in the URL. */
export function SummaryPage() {
	const { from, to } = useDateRange();
	const summary = useQuery(summaryQuery(from, to));
	const weekly = useQuery(weeklyQuery(from, to));
	const failed = summary.error ?? weekly.error;

	return (
		<section className="flex flex-col gap-6">
			<h1 className="sr-only">Summary</h1>
			{failed ? (
				<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
					Summary unavailable: {describeError(failed)}
				</p>
			) : summary.data === undefined || weekly.data === undefined ? (
				<p className="text-muted text-sm">Loading the summary…</p>
			) : (
				<>
					<WeeklyDigest weekStart={weekly.data.digestWeekStart} digest={weekly.data.digest} />
					<SummaryCardsView summary={summary.data} />
					<WeeklyReviewStrip weeks={weekly.data.weeks} review={weekly.data.review} />
					<h2 className="text-lg font-semibold">Weekly rollups</h2>
					<WeeklyRollupsView weeks={weekly.data.weeks} />
				</>
			)}
		</section>
	);
}
