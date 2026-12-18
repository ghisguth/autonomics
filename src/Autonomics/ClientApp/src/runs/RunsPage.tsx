import { useQuery } from "@tanstack/react-query";
import { useSearchParams } from "react-router";
import { ActivityDrawer, withActivity } from "../activity/ActivityDrawer";
import { describeError } from "../api/client";
import { runComparisonsQuery } from "../api/queries";
import { useDateRange } from "../dateRange/useDateRange";
import { plural } from "../format/number";
import { RunGroupView } from "./RunGroupView";
import { RunStrip } from "./RunStrip";

/** Like-for-like runs per workout type for the date range in the URL, as the API judged them; a date opens the activity detail drawer. */
export function RunsPage() {
	const { from, to } = useDateRange();
	const comparisons = useQuery(runComparisonsQuery(from, to));
	const [params, setParams] = useSearchParams();

	return (
		<section className="flex flex-col gap-6">
			<h1 className="sr-only">Runs</h1>
			<ActivityDrawer />
			{comparisons.error ? (
				<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
					Run comparisons unavailable: {describeError(comparisons.error)}
				</p>
			) : comparisons.data === undefined ? (
				<p className="text-muted text-sm">Loading the run comparisons…</p>
			) : comparisons.data.groups.length === 0 ? (
				<p className="border-hairline bg-surface text-muted rounded-lg border p-6 text-sm">No runs in this range</p>
			) : (
				<>
					<p className="text-muted text-sm">
						{plural(comparisons.data.totalRuns, "run", "runs")} in {plural(comparisons.data.groups.length, "comparison", "comparisons")}
					</p>
					<RunStrip groups={comparisons.data.groups} />
					{comparisons.data.groups.map((group, index) => (
						<RunGroupView key={`${group.workoutType}-${group.route ?? ""}`} group={group} index={index} onOpenActivity={(activityId) => setParams(withActivity(params, activityId), { state: { activityOpened: true } })} />
					))}
				</>
			)}
		</section>
	);
}
