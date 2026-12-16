import * as Dialog from "@radix-ui/react-dialog";
import { useQuery } from "@tanstack/react-query";
import { X } from "lucide-react";
import { useLocation, useNavigate, useSearchParams } from "react-router";
import { describeError } from "../api/client";
import { activityDetailQuery } from "../api/queries";
import type { ActivityKind } from "../api/types";
import { formatLocalDay } from "../format/time";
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
	const [params, setParams] = useSearchParams();
	const location = useLocation();
	const navigate = useNavigate();
	const id = params.get(ACTIVITY_PARAM);
	const activityId = id !== null && /^\d+$/.test(id) ? Number(id) : null;
	const detail = useQuery(activityDetailQuery(activityId));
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
			<Dialog.Portal>
				<Dialog.Overlay className="bg-scrim fixed inset-0 z-50" />
				<Dialog.Content
					aria-describedby={undefined}
					className="bg-surface border-hairline text-primary fixed inset-x-0 bottom-0 z-50 flex max-h-[85vh] flex-col gap-4 overflow-y-auto rounded-t-lg border-t p-4 shadow-lg sm:inset-x-auto sm:top-0 sm:right-0 sm:bottom-0 sm:max-h-none sm:w-full sm:max-w-md sm:rounded-none sm:border-t-0 sm:border-l"
				>
					<div className="flex items-center justify-between gap-2">
						<Dialog.Title className="text-lg font-semibold">{title}</Dialog.Title>
						<Dialog.Close
							aria-label="Close dialog"
							className="text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 items-center justify-center rounded-md outline-none focus-visible:outline-2"
						>
							<X className="h-4 w-4" aria-hidden />
						</Dialog.Close>
					</div>
					{detail.isPending ? (
						<p className="text-muted text-sm">Loading the activity…</p>
					) : detail.isError ? (
						<p role="alert" className="text-bad text-sm">
							{describeError(detail.error)}
						</p>
					) : (
						<ActivityDrawerView detail={detail.data} />
					)}
				</Dialog.Content>
			</Dialog.Portal>
		</Dialog.Root>
	);
}
