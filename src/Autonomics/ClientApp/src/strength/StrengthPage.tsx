import { useQuery } from "@tanstack/react-query";
import { Link, useSearchParams } from "react-router";
import { ActivityDrawer, withActivity } from "../activity/ActivityDrawer";
import { describeError } from "../api/client";
import { strengthQuery } from "../api/queries";
import { inlineLink } from "../components/linkStyles";
import { useDateRange } from "../dateRange/useDateRange";
import { StrengthOverviewView } from "./StrengthOverviewView";
import { StrengthRoutineView } from "./StrengthRoutineView";

/** Strength progression for the date range in the URL: the range at a glance, then each routine, as the API judged them; a date opens the activity detail drawer. */
export function StrengthPage() {
	const { from, to } = useDateRange();
	const strength = useQuery(strengthQuery(from, to));
	const [params, setParams] = useSearchParams();

	return (
		<section className="flex flex-col gap-6">
			<h1 className="sr-only">Strength</h1>
			<p className="text-muted text-sm">
				The advice per exercise comes from the rep ranges in{" "}
				<Link to="/settings" className={inlineLink}>
					Settings
				</Link>
				; the ≤1 RIR check stays yours.
			</p>
			<ActivityDrawer />
			{strength.error ? (
				<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
					Strength progression unavailable: {describeError(strength.error)}
				</p>
			) : strength.data === undefined ? (
				<p className="text-muted text-sm">Loading the strength progression…</p>
			) : (
				<>
					<StrengthOverviewView data={strength.data} />
					{strength.data.routines.map((routine, index) => (
						<StrengthRoutineView key={routine.routine} routine={routine} index={index} onOpenActivity={(activityId) => setParams(withActivity(params, activityId), { state: { activityOpened: true } })} />
					))}
				</>
			)}
		</section>
	);
}
