import * as Dialog from "@radix-ui/react-dialog";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { CheckCircle2, CircleAlert, Clock, FlaskConical, Loader, SkipForward, TriangleAlert, X, XCircle, type LucideIcon } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { STATUS_REFETCH_MS, statusQuery, syncRunsQuery, syncResources } from "../api/queries";
import type { SyncRunDto, SyncRunStatus } from "../api/types";
import { overlayClass } from "../components/Sheet";
import { useTimeZone } from "../dateRange/timeZone";
import { formatAge, formatDurationCompact, formatInstant, formatLocalDay, formatShortAge } from "../format/time";
import { describeFailedSteps, describeSyncError } from "./syncError";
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
	/** The next scheduled sync (ISO instant), or `null` while the status is unknown or failed. */
	nextScheduledSyncAt: string | null;
	/** The newest run when it is a cool-down skip shown behind `latestRun` (the run that started the cool-down), else `null`. */
	skippedAttempt?: SyncRunDto | null;
}

/** The runs read for the status: enough to find the run behind a cool-down skip. */
const RUNS_READ = 5;

function isCoolDownSkip(run: SyncRunDto): boolean {
	return run.status === "skipped" && run.error === "CoolingDown";
}

/** The run to show, newest first: a cool-down skip gives way to the run that started the cool-down and is reported as the skipped attempt. */
function pickShownRun(runs: readonly SyncRunDto[] | undefined): { shown: SyncRunDto | null; skippedAttempt: SyncRunDto | null } {
	const newest = runs?.[0] ?? null;
	if (!runs || !newest || !isCoolDownSkip(newest)) {
		return { shown: newest, skippedAttempt: null };
	}

	const cause = runs.find((run) => !isCoolDownSkip(run) && run.coolDownUntil !== null);
	return cause ? { shown: cause, skippedAttempt: newest } : { shown: newest, skippedAttempt: null };
}

const pillClass = "inline-flex shrink-0 items-center gap-1.5 text-sm whitespace-nowrap max-sm:pl-2";

/** The icon and the full text; below `sm` the text is screen-reader only and `short` (a narrow age) shows instead. */
function PillContent({ icon: Icon, text, short }: { icon: LucideIcon; text: string; short?: string }) {
	return (
		<>
			<Icon className="h-4 w-4 shrink-0" aria-hidden />
			<span className="sr-only sm:not-sr-only">{text}</span>
			{short !== undefined && (
				<span aria-hidden className="sm:hidden">
					{short}
				</span>
			)}
		</>
	);
}

function Pill({ icon, tone, text, short, title }: { icon: LucideIcon; tone: string; text: string; short?: string; title?: string }) {
	return (
		<span className={`${pillClass} ${tone}`} title={title}>
			<PillContent icon={icon} text={text} short={short} />
		</span>
	);
}

function Row({ label, children }: { label: string; children: React.ReactNode }) {
	return (
		<div className="flex flex-col gap-0.5">
			<dt className="text-muted text-xs">{label}</dt>
			<dd className="text-sm">{children}</dd>
		</div>
	);
}

function formatWindow(run: SyncRunDto): string {
	return run.windowFrom && run.windowTo ? `${formatLocalDay(run.windowFrom)} – ${formatLocalDay(run.windowTo)}` : "—";
}

/** The newest run in full: what it did, what failed, where the next one resumes and whether Garmin calls are paused. */
function SyncDetails({ run, now, timeZone, nextScheduledSyncAt, skippedAttempt }: { run: SyncRunDto; now: Date; timeZone: string; nextScheduledSyncAt: string | null; skippedAttempt: SyncRunDto | null }) {
	const sentence = describeSyncError(run);
	const running = run.status === "running";
	const seconds = run.finishedAt ? Math.round((new Date(run.finishedAt).getTime() - new Date(run.startedAt).getTime()) / 1000) : null;
	const pausedUntil = run.coolDownUntil ? `Garmin calls paused until ${formatInstant(run.coolDownUntil, timeZone)}${new Date(run.coolDownUntil) > now ? "" : " (over)"}` : null;
	return (
		<dl className="flex flex-col gap-3">
			<Row label="Status">
				{looks[run.status].text.replace(", started", "")} · {run.trigger}
			</Row>
			<Row label="Started">{formatInstant(run.startedAt, timeZone)}</Row>
			{!running && <Row label="Finished">{run.finishedAt ? `${formatInstant(run.finishedAt, timeZone)}${seconds === null ? "" : ` (${formatDurationCompact(seconds)})`}` : "—"}</Row>}
			<Row label="Window">{formatWindow(run)}</Row>
			{!running && (
				<Row label="Stored">
					{run.dailyUpserts} daily {run.dailyUpserts === 1 ? "payload" : "payloads"}, {run.activitiesAdded} {run.activitiesAdded === 1 ? "activity" : "activities"} added
				</Row>
			)}
			{!running && run.error && (
				<Row label="Error">
					{sentence && <p>{sentence}</p>}
					<p className="text-muted mt-1 font-mono text-xs break-words">{run.error}</p>
				</Row>
			)}
			{!running && sentence && !run.error && <Row label="Note">{sentence}</Row>}
			{!running && run.failedSteps.length > 0 && (
				<Row label="Failed steps">
					<ul>
						{describeFailedSteps(run.failedSteps).map((line) => (
							<li key={line}>{line}</li>
						))}
						{run.failures > run.failedSteps.length && <li className="text-muted">{`and ${run.failures - run.failedSteps.length} more not stored`}</li>}
					</ul>
				</Row>
			)}
			{!running && run.failedSteps.length === 0 && run.failedEndpoints.length > 0 && (
				<Row label="Failed endpoints">
					<ul>
						{run.failedEndpoints.map((e) => (
							<li key={`${e.section}/${e.name}`}>
								{e.name}: {e.failed} failed
							</li>
						))}
					</ul>
				</Row>
			)}
			{!running && run.resumeFrom && <Row label="Next run">Next run resumes from {formatLocalDay(run.resumeFrom)}</Row>}
			{!running && pausedUntil && <Row label="Cool-down">{pausedUntil}</Row>}
			{skippedAttempt && <Row label="Latest attempt">{`Skipped at ${formatInstant(skippedAttempt.finishedAt ?? skippedAttempt.startedAt, timeZone)}: ${describeSyncError(skippedAttempt)}`}</Row>}
			{nextScheduledSyncAt && <Row label="Next scheduled run">{`${formatInstant(nextScheduledSyncAt, timeZone)}${new Date(nextScheduledSyncAt) > now ? "" : " (due)"}`}</Row>}
		</dl>
	);
}

/** The last sync as an icon, a token colour, its age and, in the tooltip, the exact instant (and the error of a failed run). */
export function StatusBarView({ latestRun, error, now, timeZone, nextScheduledSyncAt, skippedAttempt = null }: StatusBarViewProps) {
	if (error && !latestRun) {
		return <Pill icon={CircleAlert} tone="text-caution" text="Sync status unavailable" title={error.message} />;
	}

	if (!latestRun) {
		return <Pill icon={Clock} tone="text-muted" text="No sync yet" />;
	}

	const look = looks[latestRun.status];
	const instant = (look.from === "finishedAt" ? latestRun.finishedAt : null) ?? latestRun.startedAt;
	const base = (latestRun.status === "failed" || latestRun.status === "partial") && latestRun.error ? `${formatInstant(instant, timeZone)}: ${latestRun.error}` : formatInstant(instant, timeZone);
	const title = skippedAttempt ? `${base} (latest attempt skipped)` : base;
	const attempt = skippedAttempt ? ", latest attempt skipped" : "";
	return (
		<Dialog.Root>
			<Dialog.Trigger className={`${pillClass} ${look.tone} focus-visible:outline-brand cursor-pointer rounded-md outline-none focus-visible:outline-2`} title={title}>
				<PillContent icon={look.icon} text={`${look.text} · ${formatAge(instant, now)}${attempt}`} short={formatShortAge(instant, now)} />
			</Dialog.Trigger>
			<Dialog.Portal>
				<Dialog.Overlay className={overlayClass} />
				<Dialog.Content
					aria-describedby={undefined}
					className="bg-surface border-hairline text-primary fixed inset-x-0 bottom-0 z-50 flex max-h-[85vh] flex-col gap-4 overflow-y-auto rounded-t-lg border-t p-4 shadow-lg sm:inset-x-auto sm:right-4 sm:left-auto sm:w-96 sm:rounded-lg sm:border"
				>
					<div className="flex items-center justify-between gap-2">
						<Dialog.Title className="text-lg font-semibold">Last sync</Dialog.Title>
						<Dialog.Close
							aria-label="Close dialog"
							className="text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 items-center justify-center rounded-md outline-none focus-visible:outline-2"
						>
							<X className="h-4 w-4" aria-hidden />
						</Dialog.Close>
					</div>
					<SyncDetails run={latestRun} now={now} timeZone={timeZone} nextScheduledSyncAt={nextScheduledSyncAt} skippedAttempt={skippedAttempt} />
				</Dialog.Content>
			</Dialog.Portal>
		</Dialog.Root>
	);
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

/** Reads `GET /api/sync/runs?limit=5`, follows a running sync closely, and refreshes the page's data when a run finishes. */
export function StatusBar() {
	const queryClient = useQueryClient();
	const timeZone = useTimeZone();
	const { data, error, isPending, isSuccess } = useQuery({ ...syncRunsQuery(RUNS_READ), refetchInterval: (query) => syncRunsRefetchInterval(query.state.data?.[0]) });
	const status = useQuery({ ...statusQuery(), refetchInterval: STATUS_REFETCH_MS });
	const latest = data?.[0];
	const { shown, skippedAttempt } = pickShownRun(data);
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

	return <StatusBarView latestRun={shown} skippedAttempt={skippedAttempt} error={error} now={now} timeZone={timeZone} nextScheduledSyncAt={status.data?.nextScheduledSyncAt ?? null} />;
}
