import { ChevronRight } from "lucide-react";
import type { ReactNode } from "react";
import { Link } from "react-router";
import type { DailyWellnessDto, RunComparisonsResponse, StrengthResponse, WellnessResponse } from "../api/types";
import { Sparkline } from "../components/charts/Sparkline";
import { actionLink } from "../components/linkStyles";
import { StatusChip } from "../components/StatusChip";
import { addDays, rangeSearch, type DateRange } from "../dateRange/range";
import { acwrStatusLabel, acwrStatusTone, loadBalanceFeedbackLabel } from "../format/labels";
import { formatDecimal, formatGrouped, formatKm, formatWhole, plural } from "../format/number";
import { formatDayRange, formatLocalDay } from "../format/time";
import { LoadFocusRow, OptimalRangeLegend } from "../wellness/LoadFocusBars";
import { phaseBands } from "../wellness/phaseBands";
import { acuteSnapshot, activitiesOn, loadFocus, runsInWindow, snapshotWindows, stepsCompliance, strengthInWindow, vo2Snapshot, WELLNESS_DAYS, type StepsCompliance } from "./snapshot";

/** A read as the tiles see it: the container maps its query to this, so the view needs no query client. */
export type Remote<T> = { readonly state: "pending" } | { readonly state: "error"; readonly message: string } | { readonly state: "ready"; readonly data: T };

interface Props {
	readonly range: Pick<DateRange, "from" | "to">;
	/** The calendar day of now in the app's zone, passed in: the view never reads the clock. */
	readonly today: string;
	/** The URL search string, of which only the range travels on to the linked pages. */
	readonly search: string;
	readonly wellness: Remote<WellnessResponse>;
	readonly runs: Remote<RunComparisonsResponse>;
	readonly strength: Remote<StrengthResponse>;
}

/** A page path with the range of the URL, and optionally the wellness family. */
function href(path: string, search: string, family?: string): string {
	const params = new URLSearchParams(rangeSearch(search));
	if (family !== undefined) {
		params.set("family", family);
	}

	const text = params.toString();
	return text === "" ? path : `${path}?${text}`;
}

const lastDays = `in the last ${WELLNESS_DAYS} days`;

function TileLink({ to, children }: { to: string; children: ReactNode }) {
	return (
		<Link to={to} className={`${actionLink} -mx-1 mt-auto min-h-11 self-start px-1`}>
			{children}
			<ChevronRight aria-hidden className="size-4" />
		</Link>
	);
}

function Tile({ title, children }: { title: string; children: ReactNode }) {
	return (
		<div className="border-hairline bg-surface flex min-w-0 flex-col gap-1 rounded-lg border p-4">
			<h3 className="text-secondary text-sm font-medium">{title}</h3>
			{children}
		</div>
	);
}

const pending = <p className="text-muted text-sm">Loading…</p>;

function failed(what: string, message: string) {
	return (
		<p role="alert" className="text-bad text-sm">
			{what} unavailable: {message}
		</p>
	);
}

/** The wellness days of a tile, or the loading, error or empty line that stands in for them. */
function WellnessTile({
	title,
	wellness,
	empty,
	link,
	children,
}: {
	title: string;
	wellness: Remote<WellnessResponse>;
	empty: string;
	link: { to: string; label: string };
	children: (days: readonly DailyWellnessDto[], response: WellnessResponse) => ReactNode | null;
}) {
	let body: ReactNode;
	if (wellness.state === "pending") {
		body = pending;
	} else if (wellness.state === "error") {
		body = failed(title, wellness.message);
	} else {
		body = children(wellness.data.days, wellness.data) ?? <p className="text-muted text-sm">{empty}</p>;
	}

	return (
		<Tile title={title}>
			<div className="flex flex-1 flex-col gap-1">{body}</div>
			<TileLink to={link.to}>{link.label}</TileLink>
		</Tile>
	);
}

function Hero({ children }: { children: ReactNode }) {
	return <p className="text-2xl font-semibold whitespace-nowrap tabular-nums">{children}</p>;
}

function StepsSection({ wellness, stepsWindow }: { wellness: Remote<WellnessResponse>; stepsWindow: { from: string; to: string } }) {
	if (wellness.state === "pending") {
		return pending;
	}

	if (wellness.state === "error") {
		return failed("Daily steps", wellness.message);
	}

	const compliance = stepsCompliance(wellness.data.days, stepsWindow);
	if (compliance === null) {
		return <p className="text-muted text-sm">No step goals in the last 7 days</p>;
	}

	return (
		<>
			<p className="text-muted text-xs whitespace-nowrap">Steps · {formatDayRange(stepsWindow.from, stepsWindow.to)}</p>
			<p className="text-sm whitespace-nowrap tabular-nums">
				{compliance.met} / {plural(compliance.judged, "day", "days")} met
			</p>
			<StepsStrip compliance={compliance} />
			<p className="text-secondary text-xs whitespace-nowrap tabular-nums">
				{formatGrouped(compliance.latest.steps, 0)} / {formatGrouped(compliance.latest.stepGoal, 0)} steps
			</p>
		</>
	);
}

function WeekTile({ range, today, search, wellness, runs, strength }: Pick<Props, "range" | "today" | "search" | "wellness" | "runs" | "strength">) {
	const { week } = snapshotWindows(range);
	// Today's steps are still counting, so the steps section judges the seven complete days before it when the range ends today.
	const stepsWindow = range.to === today ? { from: addDays(range.to, -7), to: addDays(range.to, -1) } : week;
	const allPending = wellness.state === "pending" && runs.state === "pending" && strength.state === "pending";
	const runCount = runs.state === "ready" ? runsInWindow(runs.data, week) : null;
	const liftCount = strength.state === "ready" ? strengthInWindow(strength.data, week) : null;
	const nothing = runCount !== null && liftCount !== null && runCount.count === 0 && liftCount.count === 0;
	const activities = activitiesOn(runs.state === "ready" ? runs.data : undefined, strength.state === "ready" ? strength.data : undefined, range.to);

	let runsLine: ReactNode = null;
	if (runs.state === "pending") {
		runsLine = pending;
	} else if (runs.state === "error") {
		runsLine = failed("Runs", runs.message);
	} else if (runCount !== null) {
		runsLine = (
			<p className="text-sm whitespace-nowrap tabular-nums">
				{plural(runCount.count, "run", "runs")}
				{runCount.count === 0 ? null : <> · {runCount.km === null ? <span title="No distance recorded">—</span> : formatKm(runCount.km)}</>}
			</p>
		);
	}

	let liftLine: ReactNode = null;
	if (strength.state === "pending") {
		liftLine = pending;
	} else if (strength.state === "error") {
		liftLine = failed("Strength", strength.message);
	} else if (liftCount !== null) {
		liftLine = (
			<p className="text-sm whitespace-nowrap tabular-nums">
				{plural(liftCount.count, "session", "sessions")}
				{liftCount.count === 0 ? null : <> · {liftCount.sets === null ? <span title="No sets recorded">—</span> : plural(liftCount.sets, "set", "sets")}</>}
			</p>
		);
	}

	return (
		<Tile title="Last 7 days">
			<div className="flex flex-1 flex-col gap-1">
				{allPending ? (
					pending
				) : (
					<>
						<p className="text-muted text-xs whitespace-nowrap">{formatDayRange(week.from, week.to)}</p>
						{nothing ? (
							<p className="text-muted text-sm">No runs or strength in the last 7 days</p>
						) : (
							<>
								{runsLine}
								{liftLine}
								<p className="text-muted mt-1 text-xs whitespace-nowrap">{range.to === today ? "Today" : formatLocalDay(range.to)}</p>
								{activities.length === 0 ? (
									<p className="text-muted text-sm">Nothing logged</p>
								) : (
									<ul className="text-sm">
										{activities.map((activity, index) => (
											<li key={`${activity.name}-${index}`} className="whitespace-nowrap">
												{activity.detail === null ? activity.name : `${activity.name} · ${activity.detail}`}
											</li>
										))}
									</ul>
								)}
							</>
						)}
						<div className="border-hairline mt-2 flex flex-col gap-1 border-t pt-2">
							<StepsSection wellness={wellness} stepsWindow={stepsWindow} />
						</div>
					</>
				)}
			</div>
			<div className="mt-auto flex flex-wrap gap-x-4">
				<TileLink to={href("/runs", search)}>All runs</TileLink>
				<TileLink to={href("/strength", search)}>All strength</TileLink>
				<TileLink to={href("/wellness", search, "activity")}>Steps trend</TileLink>
			</div>
		</Tile>
	);
}

function StepsStrip({ compliance }: { compliance: StepsCompliance }) {
	const label = (day: StepsCompliance["days"][number]) =>
		`${formatLocalDay(day.date)}: ${day.steps === null ? "no steps" : `${formatGrouped(day.steps, 0)} steps`}${day.stepGoal === null ? ", no goal" : ` of ${formatGrouped(day.stepGoal, 0)} goal`}`;
	return (
		<div className="flex gap-1">
			{compliance.days.map((day) => (
				<span key={day.date} role="img" aria-label={label(day)} className={`${day.met === null ? "bg-hairline" : day.met ? "bg-good" : "bg-bad"} h-3 min-w-0 flex-1 rounded-sm`} />
			))}
		</div>
	);
}

/** The Dashboard's four tiles under the throttle: what the form is (VO2 max), where the load sits, how it compares with the usual, and what the last week held including daily steps against each day's own Garmin goal. Props in, markup out. */
export function TrainingSnapshotView({ range, today, search, wellness, runs, strength }: Props) {
	const windows = snapshotWindows(range);
	return (
		<section aria-labelledby="training-snapshot" className="flex flex-col gap-2">
			<h2 id="training-snapshot" className="text-muted text-sm font-medium">
				Training snapshot
			</h2>
			<div data-testid="snapshot-grid" className="grid grid-cols-1 gap-4 sm:grid-cols-2">
				<WellnessTile title="VO2 max" wellness={wellness} empty={`No VO2 max ${lastDays}`} link={{ to: href("/wellness", search, "vo2"), label: "VO2 max trend" }}>
					{(days, response) => {
						const vo2 = vo2Snapshot(days, response.vo2Trend);
						if (vo2 === null) {
							return null;
						}

						return (
							<>
								<Hero>
									{formatDecimal(vo2.value)} <span className="text-muted text-xs font-normal">ml/kg/min</span>
								</Hero>
								<div className="flex flex-wrap items-center gap-x-2 gap-y-1">
									{vo2.phase === null ? null : <StatusChip tone={vo2.phase.tone}>{vo2.phase.label}</StatusChip>}
									{vo2.date === range.to ? null : <span className="text-muted text-xs whitespace-nowrap">as of {formatLocalDay(vo2.date)}</span>}
								</div>
								{response.vo2Trend === null ? null : (
									<Sparkline {...windows.wellness} height="h-14" points={response.vo2Trend.days.map((day) => ({ date: day.date, value: day.rollingMean }))} bands={phaseBands(response.vo2Trend.phases)} />
								)}
							</>
						);
					}}
				</WellnessTile>
				<WellnessTile title="Load focus" wellness={wellness} empty={`No load balance ${lastDays}`} link={{ to: href("/wellness", search, "load"), label: "Load balance" }}>
					{(days) => {
						const focus = loadFocus(days);
						if (focus === null) {
							return null;
						}

						return (
							<>
								{focus.feedback === null ? null : <p className="text-base font-semibold">{loadBalanceFeedbackLabel(focus.feedback)}</p>}
								<div className="@container flex flex-col gap-2">
									{focus.bars.map((bar) => (
										<LoadFocusRow key={bar.label} label={bar.label} value={bar.value} target={bar.target} scale={bar.scale} fill={bar.fill} />
									))}
									{focus.bars.some((bar) => bar.target !== null) ? <OptimalRangeLegend /> : null}
								</div>
							</>
						);
					}}
				</WellnessTile>
				<WellnessTile title="Acute:chronic" wellness={wellness} empty={`No acute load ${lastDays}`} link={{ to: href("/wellness", search, "load"), label: "Acute load" }}>
					{(days) => {
						const acute = acuteSnapshot(days);
						if (acute === null) {
							return null;
						}

						return (
							<>
								<Hero>{acute.chronic === null ? formatWhole(acute.acute) : `${formatWhole(acute.acute)} / ${formatWhole(acute.chronic)}`}</Hero>
								<div className="flex flex-wrap items-center gap-x-2 gap-y-1">
									{acute.acwr === null ? null : <span className="text-secondary text-sm whitespace-nowrap tabular-nums">ACWR {formatDecimal(acute.acwr, 2)}</span>}
									{acute.status === null ? null : <StatusChip tone={acwrStatusTone(acute.status)}>{acwrStatusLabel(acute.status)}</StatusChip>}
								</div>
								<Sparkline {...windows.acute} height="h-14" points={days.map((day) => ({ date: day.date, value: day.acuteLoad, low: day.acuteLoadOptimalMin, high: day.acuteLoadOptimalMax }))} />
							</>
						);
					}}
				</WellnessTile>
				<WeekTile range={range} today={today} search={search} wellness={wellness} runs={runs} strength={strength} />
			</div>
		</section>
	);
}
