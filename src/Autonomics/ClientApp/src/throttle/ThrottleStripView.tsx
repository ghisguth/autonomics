import { useRef, useState, type KeyboardEvent, type ReactNode } from "react";
import type { DayTagsDto, ThrottleCondition, ThrottleDayDto, ThrottleVerdict } from "../api/types";
import { dayTagList } from "../format/labels";
import { plural } from "../format/number";
import { formatLocalDay, formatShortDay } from "../format/time";

const conditionLabel: Record<ThrottleCondition, string> = { green: "Green", red: "Red", unknown: "Unknown" };
const verdictLabel: Record<ThrottleVerdict, string> = { fired: "Fired", clear: "Clear", noData: "No data" };

/** Every cell keeps the size and border of a filled one; an empty cell only has its fill taken away. The cells stay a dense visual target: the 44 px touch path is the preview's Previous/Next day buttons, not the cells. */
const cellBase = "h-5 min-w-1 flex-1 border";
/** The app's focus-visible style, as on the tag chips and the range stepper. */
const cellFocus = "outline-none focus-visible:outline-2 focus-visible:outline-brand";
const filled = "border-transparent";
/** Softer in light mode by opacity on the status tokens; dark keeps the solid fill. */
const goodFill = "bg-good/80 dark:bg-good";
const badFill = "bg-bad/80 dark:bg-bad";
const empty = "border-hairline-strong";

const conditionFill: Record<ThrottleCondition, string> = { green: `${goodFill} ${filled}`, red: `${badFill} ${filled}`, unknown: empty };
const verdictFill: Record<ThrottleVerdict, string> = { fired: `${badFill} ${filled}`, clear: `${goodFill} ${filled}`, noData: empty };

const signals = [
	{ key: "hrv", label: "HRV", firedAs: "HRV" },
	{ key: "sleep", label: "Sleep", firedAs: "sleep" },
	{ key: "readiness", label: "Readiness", firedAs: "readiness" },
	{ key: "shortSleep", label: "Short sleep", firedAs: "short sleep" },
	{ key: "hrvFalling", label: "HRV falling", firedAs: "HRV falling" },
] as const;

function conditionTitle(day: ThrottleDayDto): string {
	const fired = signals.filter((signal) => day[signal.key].verdict === "fired").map((signal) => signal.firedAs);
	const names = fired.length > 1 ? `${fired.slice(0, -1).join(", ")} and ${fired[fired.length - 1]}` : fired.join("");
	return `${formatLocalDay(day.date)}: ${conditionLabel[day.condition]}${fired.length === 0 ? "" : `; ${names} fired`}`;
}

/** A faint divider in the gap before a Monday cell; drawn over the gap, so no cell changes its width. */
const mondayDivider = "relative before:absolute before:-top-1 before:bottom-0 before:-left-px before:w-px before:bg-hairline-strong";

/** The weekday and month are read from the `YYYY-MM-DD` parts, never in the browser's zone. */
function isMonday(day: string): boolean {
	const [year, month, date] = day.split("-").map(Number);
	return new Date(Date.UTC(year, month - 1, date)).getUTCDay() === 1;
}

/** The first day of a month in range, with its month label; more than this many labels drop every other one on a phone. */
const monthLabelsOnPhone = 6;
/** Labels this close to the end are anchored to the cell's right edge so they never overflow the strip. */
const endCells = 3;

/** The first day of a month in range, with its month label; a January of a multi-year range (first and last day differ in year) carries the year, so the strip does not show `Jan` three times. */
function monthTicks(days: readonly ThrottleDayDto[]): { index: number; label: string }[] {
	const first = days[0]?.date;
	const last = days.at(-1)?.date;
	const multiYear = first !== undefined && last !== undefined && first.slice(0, 4) !== last.slice(0, 4);
	return days.flatMap((day, index) => {
		if (!day.date.endsWith("-01")) {
			return [];
		}

		const month = formatShortDay(day.date).split(" ")[0];
		return [{ index, label: multiYear && month === "Jan" ? `Jan '${day.date.slice(2, 4)}` : month }];
	});
}

function cellClass(day: ThrottleDayDto, fill: string): string {
	return `${cellBase} ${fill}${isMonday(day.date) ? ` ${mondayDivider}` : ""}`;
}

function MonthAxis({ days }: { days: readonly ThrottleDayDto[] }) {
	const ticks = monthTicks(days);
	const byIndex = new Map(ticks.map((tick, order) => [tick.index, { label: tick.label, order }]));
	return (
		<div data-testid="month-axis" className="flex items-center gap-2">
			<span className="w-20 shrink-0" />
			<div className="flex h-4 min-w-0 flex-1 gap-px">
				{days.map((day, index) => {
					const tick = byIndex.get(index);
					const hide = tick !== undefined && ticks.length > monthLabelsOnPhone && tick.order % 2 === 1;
					return (
						<span key={day.date} className="relative flex-1">
							{tick !== undefined && (
								<span data-testid="month-tick" className={`text-muted absolute top-0 text-xs whitespace-nowrap tabular-nums ${index >= days.length - endCells ? "right-0" : "left-0"} ${hide ? "max-sm:hidden" : ""}`}>
									{tick.label}
								</span>
							)}
						</span>
					);
				})}
			</div>
		</div>
	);
}

function Legend({ fill, label }: { fill: string; label: string }) {
	return (
		<span className="inline-flex items-center gap-1">
			<span aria-hidden className={`inline-block h-3 w-3 ${fill}`} />
			{label}
		</span>
	);
}

/** One cell per day for the condition, for each signal and for the Tags row, so a threshold's effect and every tagged day show over the whole range; the condition cells select a day for `children`. */
export function ThrottleStripView({
	days,
	selectedDate,
	onSelectDay,
	tags = [],
	children,
}: {
	days: readonly ThrottleDayDto[];
	selectedDate: string | null;
	onSelectDay: (date: string | null) => void;
	tags?: readonly DayTagsDto[];
	children?: ReactNode;
}) {
	const count = (condition: ThrottleCondition) => days.filter((day) => day.condition === condition).length;
	const hasData = days.some((day) => day.condition !== "unknown");
	const tagsByDate = new Map(tags.map((day) => [day.date, day.tags]));
	const cellRefs = useRef<(HTMLButtonElement | null)[]>([]);
	// One Tab stop per row: the selected day's cell while a day is selected, else the last focused cell.
	const selectedIndex = days.findIndex((day) => day.date === selectedDate);
	const [lastFocused, setLastFocused] = useState(0);
	const tabbableIndex = selectedIndex >= 0 ? selectedIndex : Math.min(Math.max(0, lastFocused), days.length - 1);
	const moveSelection = (to: number) => {
		const index = Math.min(days.length - 1, Math.max(0, to));
		onSelectDay(days[index].date);
		cellRefs.current[index]?.focus();
	};
	const onCellKeyDown = (event: KeyboardEvent<HTMLButtonElement>, index: number) => {
		const moves: Record<string, number> = { ArrowLeft: index - 1, ArrowRight: index + 1, Home: 0, End: days.length - 1 };
		const to = moves[event.key];
		if (to === undefined) {
			return;
		}
		event.preventDefault();
		moveSelection(to);
	};

	return (
		<section aria-label="Readiness Throttle history" className="border-hairline bg-surface rounded-lg border p-4">
			<h2 className="text-lg font-semibold">Readiness Throttle by day</h2>
			{!hasData ? (
				<p className="text-muted mt-3 text-sm">No wellness data in this range</p>
			) : (
				<>
					<p className="text-secondary mt-1 text-sm tabular-nums">{`${plural(days.length, "day", "days")}: ${count("green")} Green, ${count("red")} Red, ${count("unknown")} Unknown`}</p>
					{children}
					<div className="mt-3 overflow-x-auto">
						<div data-testid="strip-grid" className="flex flex-col gap-1">
							<div className="flex items-center gap-2">
								<span className="text-muted w-20 shrink-0 text-xs">Condition</span>
								<div role="toolbar" aria-label="Days in the strip; arrow keys move" className="flex min-w-0 flex-1 gap-px">
									{days.map((day, index) => (
										<button
											key={day.date}
											type="button"
											ref={(element) => {
												cellRefs.current[index] = element;
											}}
											title={conditionTitle(day)}
											aria-label={conditionTitle(day)}
											aria-pressed={day.date === selectedDate}
											tabIndex={index === tabbableIndex ? 0 : -1}
											onClick={() => onSelectDay(day.date === selectedDate ? null : day.date)}
											onKeyDown={(event) => onCellKeyDown(event, index)}
											onFocus={() => setLastFocused(index)}
											className={`appearance-none ${cellClass(day, conditionFill[day.condition])} ${cellFocus} cursor-pointer`}
										/>
									))}
								</div>
							</div>
							{signals.map((signal) => (
								<div key={signal.key} className="flex items-center gap-2">
									<span className="text-muted w-20 shrink-0 text-xs">{signal.label}</span>
									<div className="flex min-w-0 flex-1 gap-px">
										{days.map((day) => (
											<span key={day.date} title={`${formatLocalDay(day.date)}, ${signal.label}: ${verdictLabel[day[signal.key].verdict]}`} className={cellClass(day, verdictFill[day[signal.key].verdict])} />
										))}
									</div>
								</div>
							))}
							<div className="flex items-center gap-2">
								<span className="text-muted w-20 shrink-0 text-xs">Tags</span>
								<div className="flex min-w-0 flex-1 gap-px">
									{days.map((day) => {
										const dayTags = tagsByDate.get(day.date) ?? [];
										// No Monday divider here: this row shows tag presence, and a tick in the gap before a Monday reads as a marker on a phone.
										return dayTags.length === 0 ? (
											<span key={day.date} className="h-3 min-w-1 flex-1" />
										) : (
											<span key={day.date} title={`${formatLocalDay(day.date)}: ${dayTagList(dayTags)}`} className="bg-muted h-3 min-w-1 flex-1" />
										);
									})}
								</div>
							</div>
							{selectedIndex >= 0 && (
								<div className="flex items-center gap-2">
									<span className="w-20 shrink-0" />
									<div className="flex min-w-0 flex-1 gap-px">
										{days.map((day, index) => (
											<div key={day.date} className="min-w-1 flex-1">
												{index === selectedIndex ? <div data-testid="selection-bar" className="bg-brand h-1" /> : null}
											</div>
										))}
									</div>
								</div>
							)}
							<MonthAxis days={days} />
						</div>
					</div>
					<div className="text-muted mt-3 flex flex-wrap gap-x-4 gap-y-1 text-xs">
						<Legend fill={`${goodFill} border border-transparent`} label="Green or clear" />
						<Legend fill={`${badFill} border border-transparent`} label="Red or fired" />
						<Legend fill="border border-hairline-strong" label="Unknown or no data" />
						<Legend fill="bg-muted" label="Tagged day" />
					</div>
					<div className="sr-only">
						<table>
							<caption>Readiness Throttle by day</caption>
							<thead>
								<tr>
									<th scope="col">Date</th>
									<th scope="col">Condition</th>
									<th scope="col">HRV</th>
									<th scope="col">Sleep</th>
									<th scope="col">Readiness</th>
									<th scope="col">Short sleep</th>
									<th scope="col">HRV falling</th>
									<th scope="col">Tags</th>
								</tr>
							</thead>
							<tbody>
								{days.map((day) => {
									const dayTags = tagsByDate.get(day.date) ?? [];
									return (
										<tr key={day.date}>
											<th scope="row">{formatLocalDay(day.date)}</th>
											<td>{conditionLabel[day.condition]}</td>
											<td>{verdictLabel[day.hrv.verdict]}</td>
											<td>{verdictLabel[day.sleep.verdict]}</td>
											<td>{verdictLabel[day.readiness.verdict]}</td>
											<td>{verdictLabel[day.shortSleep.verdict]}</td>
											<td>{verdictLabel[day.hrvFalling.verdict]}</td>
											<td>{dayTags.length === 0 ? "None" : dayTagList(dayTags)}</td>
										</tr>
									);
								})}
							</tbody>
						</table>
					</div>
				</>
			)}
		</section>
	);
}
