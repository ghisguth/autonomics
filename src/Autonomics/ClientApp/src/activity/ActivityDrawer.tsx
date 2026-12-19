import * as Dialog from "@radix-ui/react-dialog";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useLocation, useNavigate, useSearchParams } from "react-router";
import { describeError, saveWorkoutTypeOverride } from "../api/client";
import { activityDetailQuery, invalidateActivityQueries, queryKeys } from "../api/queries";
import type { ActivityKind, WorkoutType } from "../api/types";
import { Sheet, SheetTitle } from "../components/Sheet";
import { formatLocalDay } from "../format/time";
import { useOnlineStatus } from "../offline/useOnlineStatus";
import { ActivityDrawerView } from "./ActivityDrawerView";

/** The URL parameter that opens the drawer; only a run of digits is an id. */
const ACTIVITY_PARAM = "activity";

const kindLabels: Record<ActivityKind, string> = { run: "Run", strength: "Strength", swim: "Swim", other: "Other" };

/** `params` with `activity=<activityId>` set; every other parameter is kept. */
/* eslint-disable-next-line react-refresh/only-export-components -- the drawer owns its URL parameter contract (M4.47 decision 8); pure functions, so fast refresh loses nothing. */
export function withActivity(params: URLSearchParams, activityId: number): URLSearchParams {
	const next = new URLSearchParams(params);
	next.set(ACTIVITY_PARAM, String(activityId));
	return next;
}

/** `params` without `activity`; every other parameter is kept. */
/* eslint-disable-next-line react-refresh/only-export-components -- the drawer owns its URL parameter contract (M4.47 decision 8); pure functions, so fast refresh loses nothing. */
export function withoutActivity(params: URLSearchParams): URLSearchParams {
	const next = new URLSearchParams(params);
	next.delete(ACTIVITY_PARAM);
	return next;
}

/** The activity detail drawer: a bottom sheet below `sm`, a right panel from `sm`, open by `activity=<id>`; closing pops the history entry when the drawer was opened in the app (the pages set `location.state` `{ activityOpened: true }`), so Back lands on the entry before the open, and replaces otherwise, so a deep link does not strand Back. */
export function ActivityDrawer() {
	const online = useOnlineStatus();
	const [params, setParams] = useSearchParams();
	const location = useLocation();
	const navigate = useNavigate();
	const id = params.get(ACTIVITY_PARAM);
	const activityId = id !== null && /^\d+$/.test(id) ? Number(id) : null;
	const detail = useQuery(activityDetailQuery(activityId));
	const queryClient = useQueryClient();
	// The mutation only fires from the open drawer's view, so the id is set here exactly as activityDetailQuery reads it.
	const saveOverride = useMutation({
		mutationFn: (workoutType: WorkoutType | null) => saveWorkoutTypeOverride(activityId!, workoutType),
		onSuccess: (updated) => {
			queryClient.setQueryData(queryKeys.activity(activityId!), updated);
			void invalidateActivityQueries(queryClient);
		},
	});
	const title = detail.data === undefined ? "Activity" : `${kindLabels[detail.data.activity.kind]} · ${formatLocalDay(detail.data.activity.date)}`;

	return (
		<Dialog.Root
			open={activityId !== null}
			onOpenChange={(open) => {
				if (!open) {
					if ((location.state as { activityOpened?: boolean } | null)?.activityOpened === true) {
						navigate(-1);
					} else {
						setParams(withoutActivity(params), { replace: true });
					}
				}
			}}
		>
			<Sheet className="sm:inset-x-auto sm:top-0 sm:right-0 sm:bottom-0 sm:max-h-none sm:w-full sm:max-w-md sm:rounded-none sm:border-t-0 sm:border-l">
				<SheetTitle title={title} />
				{detail.isPending ? (
					<p className="text-muted text-sm">Loading the activity…</p>
				) : detail.isError ? (
					<p role="alert" className="text-bad text-sm">
						{describeError(detail.error)}
					</p>
				) : (
					<>
						{saveOverride.isError && (
							<p role="alert" className="text-bad text-sm">
								{describeError(saveOverride.error)}
							</p>
						)}
						<ActivityDrawerView detail={detail.data} onWorkoutTypeChange={(workoutType) => saveOverride.mutate(workoutType)} saving={saveOverride.isPending} offline={!online} />
					</>
				)}
			</Sheet>
		</Dialog.Root>
	);
}
