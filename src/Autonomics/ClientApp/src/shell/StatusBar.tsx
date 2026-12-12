import { useQuery, useQueryClient } from "@tanstack/react-query";
import { CheckCircle2, CircleAlert, Clock, FlaskConical, Loader, SkipForward, TriangleAlert, XCircle, type LucideIcon } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { syncRunsQuery, syncResources } from "../api/queries";
import type { SyncRunDto, SyncRunStatus } from "../api/types";
import { useTimeZone } from "../dateRange/timeZone";
import { formatAge, formatInstant, formatShortAge } from "../format/time";
import { shouldInvalidateSyncResources, syncRunsRefetchInterval } from "./syncPolling";

interface StatusLook {
	icon: LucideIcon;
	tone: string;
	text: string;
	/** The instant the age counts from; a run without a finish time falls back to its start. */
	from: "startedAt" | "finishedAt";
}

const looks: Record<SyncRunStatus, StatusLook> = {
	succeeded: { icon: CheckCircle2, tone: "text-good", text: "Synced", from: "finishedAt" },
	partial: { icon: TriangleAlert, tone: "text-caution", text: "Sync partly done", from: "finishedAt" },
	failed: { icon: XCircle, tone: "text-bad", text: "Sync failed", from: "finishedAt" },
	running: { icon: Loader, tone: "text-brand", text: "Sync running, started", from: "startedAt" },
	skipped: { icon: SkipForward, tone: "text-caution", text: "Sync skipped", from: "finishedAt" },
	stub: { icon: FlaskConical, tone: "text-muted", text: "Sync stub, Garmin not contacted", from: "finishedAt" },
};

interface StatusBarViewProps {
	/** The newest sync run, or `null` when none was recorded yet. */
	latestRun: SyncRunDto | null;
	/** Why the runs could not be read, or `null`. */
	error: Error | null;
	now: Date;
	/** The calendar zone the tooltip's wall clock is shown in. */
	timeZone: string;
}

/** The icon and the full text; below `sm` the text is screen-reader only and `short` (a narrow age) shows instead. */
function Pill({ icon: Icon, tone, text, short, title }: { icon: LucideIcon; tone: string; text: string; short?: string; title?: string }) {
	return (
		<span className={`inline-flex shrink-0 items-center gap-1.5 text-sm whitespace-nowrap max-sm:pl-2 ${tone}`} title={title}>
			<Icon className="h-4 w-4 shrink-0" aria-hidden />
			<span className="sr-only sm:not-sr-only">{text}</span>
			{short !== undefined && (
				<span aria-hidden className="sm:hidden">
					{short}
				</span>
			)}
		</span>
	);
}

/** The last sync as an icon, a token colour, its age and, in the tooltip, the exact instant (and the error of a failed run). */
export function StatusBarView({ latestRun, error, now, timeZone }: StatusBarViewProps) {
	if (error) {
		return <Pill icon={CircleAlert} tone="text-caution" text="Sync status unavailable" title={error.message} />;
	}

	if (!latestRun) {
		return <Pill icon={Clock} tone="text-muted" text="No sync yet" />;
	}

	const look = looks[latestRun.status];
	const instant = (look.from === "finishedAt" ? latestRun.finishedAt : null) ?? latestRun.startedAt;
	const title = (latestRun.status === "failed" || latestRun.status === "partial") && latestRun.error ? `${formatInstant(instant, timeZone)}: ${latestRun.error}` : formatInstant(instant, timeZone);
	return <Pill icon={look.icon} tone={look.tone} text={`${look.text} · ${formatAge(instant, now)}`} short={formatShortAge(instant, now)} title={title} />;
}

const ageTickMs = 30_000;

/** The current time, re-read every 30 s so an age keeps moving while the query data is unchanged. */
function useNow(): Date {
	const [now, setNow] = useState(() => new Date());
	useEffect(() => {
		const id = setInterval(() => setNow(new Date()), ageTickMs);
		return () => clearInterval(id);
	}, []);
	return now;
}

/** Reads `GET /api/sync/runs?limit=1`, follows a running sync closely, and refreshes the page's data when a run finishes. */
export function StatusBar() {
	const queryClient = useQueryClient();
	const timeZone = useTimeZone();
	const { data, error, isPending, isSuccess } = useQuery({ ...syncRunsQuery(1), refetchInterval: (query) => syncRunsRefetchInterval(query.state.data?.[0]) });
	const latest = data?.[0];
	const now = useNow();
	const previous = useRef<SyncRunDto | null | undefined>(undefined);

	useEffect(() => {
		if (!latest) {
			// "Read and empty" is only known after a successful read, never while loading or after an error.
			if (isSuccess) {
				previous.current = null;
			}

			return;
		}

		if (shouldInvalidateSyncResources(previous.current, latest)) {
			for (const resource of syncResources) {
				void queryClient.invalidateQueries({ queryKey: [resource] });
			}
		}

		previous.current = latest;
	}, [latest, isSuccess, queryClient]);

	if (isPending) {
		return <Pill icon={Clock} tone="text-muted" text="Checking sync…" />;
	}

	return <StatusBarView latestRun={latest ?? null} error={error} now={now} timeZone={timeZone} />;
}
