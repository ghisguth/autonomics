import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { RefreshCw } from "lucide-react";
import { describeError, startSync, type StartSyncResult } from "../api/client";
import { garminAuthQuery, syncRunsQuery } from "../api/queries";
import { OFFLINE_TITLE, useOnlineStatus } from "../offline/useOnlineStatus";
import { describeSyncError } from "./syncError";

/** Why a run was skipped, from the error the API records on it. */
function skipReason(error: string | null): string {
	if (error === null) {
		return "no reason was recorded";
	}

	return error;
}

function startedMessage({ run, alreadyRunning }: StartSyncResult): string {
	if (alreadyRunning) {
		return "A sync is already running";
	}

	if (run.status === "skipped") {
		return run.error === "CoolingDown" ? `Sync ${describeSyncError(run)?.replace(/^Skipped: /, "skipped: ")}` : `Sync skipped: ${skipReason(run.error)}`;
	}

	return "Sync started";
}

/** The "Sync now" button and a status region with the outcome of the last click. */
export function SyncNowButton() {
	const online = useOnlineStatus();
	const queryClient = useQueryClient();
	const { data: auth } = useQuery(garminAuthQuery());
	const { data: runs } = useQuery(syncRunsQuery(1));
	const start = useMutation({
		mutationFn: () => startSync(),
		onSuccess: () => queryClient.invalidateQueries({ queryKey: ["sync-runs"] }),
	});
	const connected = auth?.status === "connected";
	const running = runs?.[0]?.status === "running";
	const title = !online ? OFFLINE_TITLE : !connected ? "Log in to Garmin to sync" : running ? "A sync is running" : "Sync now";
	const message = start.isError ? `Sync failed to start: ${describeError(start.error)}` : start.isSuccess ? startedMessage(start.data) : "";

	return (
		<div className="flex items-center gap-2 max-sm:contents">
			<button
				type="button"
				aria-label="Sync now"
				title={title}
				disabled={!online || !connected || running || start.isPending}
				className="text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-md outline-none focus-visible:outline-2 disabled:opacity-50 sm:h-9 sm:w-9"
				onClick={() => start.mutate()}
			>
				<RefreshCw className={`h-4 w-4 ${running || start.isPending ? "animate-spin" : ""}`} aria-hidden />
			</button>
			<p role="status" title={message} className={`text-xs max-sm:order-last max-sm:basis-full sm:max-w-56 sm:truncate ${start.isError ? "text-bad" : "text-muted"}`}>
				{message}
			</p>
		</div>
	);
}
