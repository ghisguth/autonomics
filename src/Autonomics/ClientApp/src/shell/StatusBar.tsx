import { useQuery } from "@tanstack/react-query";
import { CheckCircle2, CircleAlert, Clock, FlaskConical, Loader, SkipForward, TriangleAlert, XCircle, type LucideIcon } from "lucide-react";
import { syncRunsQuery } from "../api/queries";
import type { SyncRunDto, SyncRunStatus } from "../api/types";
import { formatAge, formatInstant } from "../format/time";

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
}

function Pill({ icon: Icon, tone, text, title }: { icon: LucideIcon; tone: string; text: string; title?: string }) {
	return (
		<span className={`inline-flex items-center gap-1.5 text-sm ${tone}`} title={title}>
			<Icon className="h-4 w-4 shrink-0" aria-hidden />
			<span>{text}</span>
		</span>
	);
}

/** The last sync as an icon, a token colour, its age and, in the tooltip, the exact instant (and the error of a failed run). */
export function StatusBarView({ latestRun, error, now }: StatusBarViewProps) {
	if (error) {
		return <Pill icon={CircleAlert} tone="text-caution" text="Sync status unavailable" title={error.message} />;
	}

	if (!latestRun) {
		return <Pill icon={Clock} tone="text-muted" text="No sync yet" />;
	}

	const look = looks[latestRun.status];
	const instant = (look.from === "finishedAt" ? latestRun.finishedAt : null) ?? latestRun.startedAt;
	const title = (latestRun.status === "failed" || latestRun.status === "partial") && latestRun.error ? `${formatInstant(instant)}: ${latestRun.error}` : formatInstant(instant);
	return <Pill icon={look.icon} tone={look.tone} text={`${look.text} · ${formatAge(instant, now)}`} title={title} />;
}

/** Reads `GET /api/sync/runs?limit=1`; until the sync lands (M2.8) the newest run is a `stub`. */
export function StatusBar() {
	const { data, error, isPending } = useQuery(syncRunsQuery(1));
	if (isPending) {
		return <Pill icon={Clock} tone="text-muted" text="Checking sync…" />;
	}

	return <StatusBarView latestRun={data?.[0] ?? null} error={error} now={new Date()} />;
}
