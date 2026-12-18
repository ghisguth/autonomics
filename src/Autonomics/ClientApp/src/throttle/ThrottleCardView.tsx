import { CircleCheck, CircleHelp, OctagonAlert, type LucideIcon } from "lucide-react";
import type { ReactNode } from "react";
import type { ThrottleCondition, ThrottleDayDto, ThrottleHrvFallingDto, ThrottleSettings, ThrottleShortSleepDto, ThrottleSignalDto, ThrottleVerdict, TrainingWeekType } from "../api/types";
import { formatDecimal, formatMs, formatSigned } from "../format/number";
import { formatDurationCompact, formatDurationHm, formatLocalDay, formatSignedDuration } from "../format/time";
import { gateScale, type GateScale } from "./gateScale";

const conditions: Record<ThrottleCondition, { label: string; icon: LucideIcon; tone: string }> = {
	green: { label: "Green", icon: CircleCheck, tone: "bg-good-subtle text-good" },
	red: { label: "Red", icon: OctagonAlert, tone: "bg-bad-subtle text-bad" },
	unknown: { label: "Unknown", icon: CircleHelp, tone: "bg-surface-muted text-muted" },
};

const verdicts: Record<ThrottleVerdict, { label: string; tone: string }> = {
	fired: { label: "Fired", tone: "text-bad" },
	clear: { label: "Clear", tone: "text-good" },
	noData: { label: "No data", tone: "text-muted" },
};

const noValue = "No value: the baseline window has too few days with data";

const barFills: Record<ThrottleVerdict, string> = { fired: "bg-bad", clear: "bg-good", noData: "bg-muted" };

/** A number, or `—` with a tooltip saying why there is none. */
function Value({ value, format, why = noValue }: { value: number | null; format: (value: number) => string; why?: string }) {
	return value === null ? <span title={why}>—</span> : <>{format(value)}</>;
}

/** The value as a fill on a thin track, with a mark for each threshold or baseline; none when there is no value. */
function GateBar({ verdict, scale }: { verdict: ThrottleVerdict; scale: GateScale | null }) {
	if (scale === null) {
		return null;
	}

	return (
		<div data-testid="gate-bar" aria-hidden="true" className="bg-surface-muted relative mt-2 h-1 w-full rounded-full">
			<div data-testid="gate-fill" className={`absolute inset-y-0 left-0 rounded-full ${barFills[verdict]}`} style={{ width: `${scale.value}%` }} />
			{scale.marks.map((mark, index) => (mark === null ? null : <div key={index} data-testid="gate-mark" className="bg-secondary absolute -top-1 h-3 w-px" style={{ left: `${mark}%` }} />))}
		</div>
	);
}

interface GateProps {
	name: string;
	title: string;
	verdict: ThrottleVerdict;
	value: ReactNode;
	margin: string | null;
	scale: GateScale | null;
	meta: ReactNode;
}

function Gate({ name, title, verdict, value, margin, scale, meta }: GateProps) {
	const tone = verdicts[verdict];
	return (
		<div role="group" aria-label={name} title={title} className="min-w-0">
			<div className="flex items-baseline justify-between gap-2">
				<h3 className="text-sm font-medium whitespace-nowrap">{name}</h3>
				<span className={`text-sm font-medium whitespace-nowrap ${tone.tone}`}>{tone.label}</span>
			</div>
			<p className="mt-1 text-2xl font-semibold whitespace-nowrap tabular-nums">{value}</p>
			{margin !== null && <p className={`text-sm whitespace-nowrap tabular-nums ${tone.tone}`}>{margin}</p>}
			<GateBar verdict={verdict} scale={scale} />
			<p className="text-muted mt-2 text-xs whitespace-nowrap tabular-nums">{meta}</p>
		</div>
	);
}

/** `60d base 50.1`, or `base 50.1` without settings; the number is `—` with a reason when the baseline has too few days. */
function baseText(baseline: number | null, settings: ThrottleSettings | null): ReactNode {
	return (
		<>
			{settings === null ? "base " : `${settings.baselineDays}d base `}
			<Value value={baseline} format={formatDecimal} />
		</>
	);
}

/** The hover text of a gate: the averaging window and how many days the baseline rests on. */
function gateTitle(window: string, signal: ThrottleSignalDto): string {
	return `${window}, from ${signal.baselineCount} days`;
}

/** The margin to the threshold, `+7.8 vs floor`; left out when either number is missing. */
function marginText(value: number | null, threshold: number | null): string | null {
	return value === null || threshold === null ? null : `${formatSigned(value - threshold)} vs floor`;
}

function SignalGate({ name, title, signal, valueFormat, meta }: { name: string; title: string; signal: ThrottleSignalDto; valueFormat: (value: number) => string; meta: ReactNode }) {
	return (
		<Gate
			name={name}
			title={title}
			verdict={signal.verdict}
			value={<Value value={signal.value} format={valueFormat} />}
			margin={marginText(signal.value, signal.threshold)}
			scale={gateScale(signal.value, [signal.threshold, signal.baseline])}
			meta={meta}
		/>
	);
}

function ShortSleepGate({ shortSleep, settings }: { shortSleep: ThrottleShortSleepDto; settings: ThrottleSettings | null }) {
	const thresholdS = settings === null ? null : Math.round(settings.shortSleepHours * 3600);
	const title = settings === null ? "shortest night vs threshold" : `shortest of the last ${settings.shortSleepNights} nights vs ${formatDurationCompact(thresholdS!)}`;
	const value = shortSleep.shortestSleepS;
	const margin = value === null || thresholdS === null ? null : `${formatSignedDuration((Math.floor(value / 60) - Math.floor(thresholdS / 60)) * 60)} vs ${formatDurationCompact(thresholdS)}`;
	return (
		<Gate
			name="Short sleep"
			title={title}
			verdict={shortSleep.verdict}
			value={<Value value={value} format={formatDurationHm} why="No night in the window has sleep data" />}
			margin={margin}
			scale={gateScale(value, [thresholdS])}
			meta={settings === null ? `${shortSleep.nightsInWindow} nights` : `${shortSleep.nightsInWindow}/${settings.shortSleepNights} nights`}
		/>
	);
}

/** The non-voting HRV-falling gate: the 5-day change of the 7-day average, the drop limit it must beat, and last night against the floor. Two conditions, so no bar. */
function HrvFallingGate({ hrv, hrvFalling }: { hrv: ThrottleSignalDto; hrvFalling: ThrottleHrvFallingDto }) {
	const change = hrv.value === null || hrvFalling.previousValue === null ? null : hrv.value - hrvFalling.previousValue;
	return (
		<Gate
			name="HRV falling"
			title="7-day HRV average, 5-day change vs the drop limit"
			verdict={hrvFalling.verdict}
			value={<Value value={change} format={(value) => `${formatSigned(value)} ms`} why="No 5-day change: the average or its earlier window has no data" />}
			margin={hrvFalling.dropThreshold === null ? null : `vs -${formatDecimal(hrvFalling.dropThreshold)} ms`}
			scale={null}
			meta={
				<>
					last night <Value value={hrvFalling.lastNightMs} format={formatMs} why="No value for the judged night" /> · floor <Value value={hrv.threshold} format={formatMs} />
				</>
			}
		/>
	);
}

/** A week type as its badge word: `deload` reads `Deload`. */
function weekLabel(weekType: TrainingWeekType): string {
	return weekType.charAt(0).toUpperCase() + weekType.slice(1);
}

/** Today's Readiness Throttle: the condition and its directive, and what each signal said and why. */
export function ThrottleCardView({ day, settings }: { day: ThrottleDayDto; settings: ThrottleSettings | null }) {
	const condition = conditions[day.condition];
	const Icon = condition.icon;
	const windowText = (days: number | undefined) => (settings === null || days === undefined ? "average vs baseline" : `${days}-day average vs ${settings.baselineDays}-day baseline`);
	const unknownText = settings === null ? "Not enough signals have data for a verdict" : `Not enough signals have data for a verdict (at least ${settings.minimumSignals} needed)`;
	const directive = day.directive ?? (day.condition === "unknown" ? unknownText : null);

	return (
		<section aria-label="Readiness Throttle" className="border-hairline bg-surface rounded-lg border">
			<div data-testid="condition" className={`flex flex-wrap items-center gap-x-4 gap-y-1 rounded-t-lg px-4 py-3 ${condition.tone}`}>
				<Icon aria-hidden className="size-6 shrink-0" />
				<h2 className="text-xl font-semibold">Condition {condition.label}</h2>
				{day.trainingCalendar !== null && (
					<span data-testid="week-type" className="bg-surface-muted text-secondary rounded-full px-2 py-0.5 text-xs font-medium">
						Week {day.trainingCalendar.weekNumber} · {weekLabel(day.trainingCalendar.weekType)}
					</span>
				)}
				<span className="text-secondary ml-auto text-sm">{formatLocalDay(day.date)}</span>
				{day.latestOvernightDate !== null && day.latestOvernightDate < day.date && (
					<p data-testid="overnight-stale" className="text-caution w-full text-sm">
						Overnight data through {formatLocalDay(day.latestOvernightDate)}
					</p>
				)}
				{directive !== null && <p className="text-primary w-full text-sm">{directive}</p>}
			</div>
			<div data-testid="gate-strip" className="grid grid-cols-2 gap-x-4 gap-y-5 p-4 sm:grid-cols-3 lg:grid-cols-5">
				<SignalGate
					name="HRV"
					title={gateTitle(windowText(settings?.hrvAverageDays), day.hrv)}
					signal={day.hrv}
					valueFormat={formatMs}
					meta={
						<>
							{baseText(day.hrv.baseline, settings)}
							{settings !== null && (
								<>
									{" · "}
									<Value value={day.hrv.lowStatusDays} format={String} why="No night in the window has an HRV status" />/{settings.hrvStatusDays} low
								</>
							)}
						</>
					}
				/>
				<SignalGate name="Sleep" title={gateTitle(windowText(settings?.sleepAverageDays), day.sleep)} signal={day.sleep} valueFormat={formatDecimal} meta={baseText(day.sleep.baseline, settings)} />
				<SignalGate
					name="Readiness"
					title={gateTitle(windowText(settings?.readinessAverageDays), day.readiness)}
					signal={day.readiness}
					valueFormat={formatDecimal}
					meta={
						<>
							{baseText(day.readiness.baseline, settings)} · prev <Value value={day.readiness.previousValue} format={formatDecimal} why="No previous average: the day before has no data" />
						</>
					}
				/>
				<ShortSleepGate shortSleep={day.shortSleep} settings={settings} />
				<HrvFallingGate hrv={day.hrv} hrvFalling={day.hrvFalling} />
			</div>
		</section>
	);
}
