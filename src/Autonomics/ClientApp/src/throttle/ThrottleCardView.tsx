import { CircleCheck, CircleHelp, OctagonAlert, type LucideIcon } from "lucide-react";
import type { ReactNode } from "react";
import type { ThrottleCondition, ThrottleDayDto, ThrottleSettings, ThrottleShortSleepDto, ThrottleSignalDto, ThrottleVerdict } from "../api/types";
import { formatDecimal, formatMs } from "../format/number";
import { formatDurationHm, formatLocalDay } from "../format/time";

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

/** A number, or `—` with a tooltip saying why there is none. */
function Value({ value, format, why = noValue }: { value: number | null; format: (value: number) => string; why?: string }) {
	return value === null ? <span title={why}>—</span> : <>{format(value)}</>;
}

function Row({ label, children }: { label: string; children: ReactNode }) {
	return (
		<>
			<dt className="text-muted">{label}</dt>
			<dd className="text-right tabular-nums">{children}</dd>
		</>
	);
}

function SignalTile({ name, verdict, window, children }: { name: string; verdict: ThrottleVerdict; window: string; children: ReactNode }) {
	const tone = verdicts[verdict];
	return (
		<div role="group" aria-label={name} className="border-hairline rounded-lg border p-4">
			<div className="flex items-baseline justify-between gap-2">
				<h3 className="font-medium">{name}</h3>
				<span className={`text-sm font-medium ${tone.tone}`}>{tone.label}</span>
			</div>
			<p className="text-muted mt-1 text-xs">{window}</p>
			<dl className="mt-3 grid grid-cols-[1fr_auto] gap-x-4 gap-y-1 text-sm">{children}</dl>
		</div>
	);
}

function SignalPanel({ name, window, signal, valueFormat, thresholdLabel, children }: { name: string; window: string; signal: ThrottleSignalDto; valueFormat: (value: number) => string; thresholdLabel: string; children?: ReactNode }) {
	return (
		<SignalTile name={name} verdict={signal.verdict} window={window}>
			<Row label="Value">
				<Value value={signal.value} format={valueFormat} />
			</Row>
			<Row label={thresholdLabel}>
				<Value value={signal.threshold} format={valueFormat} />
			</Row>
			<Row label="Baseline">
				<Value value={signal.baseline} format={valueFormat} /> from {signal.baselineCount} days
			</Row>
			{children}
		</SignalTile>
	);
}

function ShortSleepPanel({ shortSleep, settings }: { shortSleep: ThrottleShortSleepDto; settings: ThrottleSettings | null }) {
	const thresholdS = settings === null ? null : settings.shortSleepHours * 3600;
	const window = settings === null ? "shortest night vs threshold" : `shortest of the last ${settings.shortSleepNights} nights vs ${formatDurationHm(thresholdS!)}`;
	return (
		<SignalTile name="Short sleep" verdict={shortSleep.verdict} window={window}>
			<Row label="Shortest night">
				<Value value={shortSleep.shortestSleepS} format={formatDurationHm} why="No night in the window has sleep data" />
			</Row>
			<Row label="Threshold">
				<Value value={thresholdS} format={formatDurationHm} why="Settings have not loaded" />
			</Row>
			<Row label="Nights with data">{settings === null ? shortSleep.nightsInWindow : `${shortSleep.nightsInWindow} of ${settings.shortSleepNights}`}</Row>
		</SignalTile>
	);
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
				<span className="text-secondary ml-auto text-sm">{formatLocalDay(day.date)}</span>
				{directive !== null && <p className="text-primary w-full text-sm">{directive}</p>}
			</div>
			<div className="grid gap-4 p-4 sm:grid-cols-2 xl:grid-cols-4">
				<SignalPanel name="HRV" window={windowText(settings?.hrvAverageDays)} signal={day.hrv} valueFormat={formatMs} thresholdLabel="Threshold">
					<Row label="LOW, UNBALANCED or POOR">
						<Value value={day.hrv.lowStatusDays} format={String} why="No night in the window has an HRV status" /> {settings === null ? "days" : `of ${settings.hrvStatusDays} days`}
					</Row>
				</SignalPanel>
				<SignalPanel name="Sleep" window={windowText(settings?.sleepAverageDays)} signal={day.sleep} valueFormat={formatDecimal} thresholdLabel="Floor" />
				<SignalPanel name="Readiness" window={windowText(settings?.readinessAverageDays)} signal={day.readiness} valueFormat={formatDecimal} thresholdLabel="Floor">
					<Row label={settings === null ? "Previous average" : `Previous ${settings.readinessAverageDays}-day average`}>
						<Value value={day.readiness.previousValue} format={formatDecimal} why="No previous average: the day before has no data" />
					</Row>
				</SignalPanel>
				<ShortSleepPanel shortSleep={day.shortSleep} settings={settings} />
			</div>
		</section>
	);
}
