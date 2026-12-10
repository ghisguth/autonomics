import type { ThrottleCondition, ThrottleDayDto, ThrottleVerdict } from "../api/types";
import { formatLocalDay } from "../format/time";

const conditionLabel: Record<ThrottleCondition, string> = { green: "Green", red: "Red", unknown: "Unknown" };
const verdictLabel: Record<ThrottleVerdict, string> = { fired: "Fired", clear: "Clear", noData: "No data" };

/** Every cell keeps the size and border of a filled one; an empty cell only has its fill taken away. */
const cellBase = "h-5 min-w-1 flex-1 border";
const filled = "border-transparent";
const empty = "border-hairline-strong";

const conditionFill: Record<ThrottleCondition, string> = { green: `bg-good ${filled}`, red: `bg-bad ${filled}`, unknown: empty };
const verdictFill: Record<ThrottleVerdict, string> = { fired: `bg-bad ${filled}`, clear: `bg-good ${filled}`, noData: empty };

const signals = [
	{ key: "hrv", label: "HRV", firedAs: "HRV" },
	{ key: "sleep", label: "Sleep", firedAs: "sleep" },
	{ key: "readiness", label: "Readiness", firedAs: "readiness" },
	{ key: "shortSleep", label: "Short sleep", firedAs: "short sleep" },
] as const;

function conditionTitle(day: ThrottleDayDto): string {
	const fired = signals.filter((signal) => day[signal.key].verdict === "fired").map((signal) => signal.firedAs);
	const names = fired.length > 1 ? `${fired.slice(0, -1).join(", ")} and ${fired[fired.length - 1]}` : fired.join("");
	return `${formatLocalDay(day.date)}: ${conditionLabel[day.condition]}${fired.length === 0 ? "" : `; ${names} fired`}`;
}

function Legend({ fill, label }: { fill: string; label: string }) {
	return (
		<span className="inline-flex items-center gap-1">
			<span aria-hidden className={`inline-block h-3 w-3 ${fill}`} />
			{label}
		</span>
	);
}

/** One cell per day for the condition and for each signal, so a threshold's effect shows over the whole range. */
export function ThrottleStripView({ days }: { days: readonly ThrottleDayDto[] }) {
	const count = (condition: ThrottleCondition) => days.filter((day) => day.condition === condition).length;
	const hasData = days.some((day) => day.condition !== "unknown");

	return (
		<section aria-label="Readiness Throttle history" className="border-hairline bg-surface rounded-lg border p-4">
			<h2 className="text-lg font-semibold">Readiness Throttle by day</h2>
			{!hasData ? (
				<p className="text-muted mt-3 text-sm">No wellness data in this range</p>
			) : (
				<>
					<p className="text-secondary mt-1 text-sm tabular-nums">{`${days.length} days: ${count("green")} Green, ${count("red")} Red, ${count("unknown")} Unknown`}</p>
					<div className="mt-3 overflow-x-auto">
						<div data-testid="strip-grid" aria-hidden="true" className="flex flex-col gap-1">
							<div className="flex items-center gap-2">
								<span className="text-muted w-20 shrink-0 text-xs">Condition</span>
								<div className="flex min-w-0 flex-1 gap-px">
									{days.map((day) => (
										<span key={day.date} title={conditionTitle(day)} className={`${cellBase} ${conditionFill[day.condition]}`} />
									))}
								</div>
							</div>
							{signals.map((signal) => (
								<div key={signal.key} className="flex items-center gap-2">
									<span className="text-muted w-20 shrink-0 text-xs">{signal.label}</span>
									<div className="flex min-w-0 flex-1 gap-px">
										{days.map((day) => (
											<span key={day.date} title={`${formatLocalDay(day.date)}, ${signal.label}: ${verdictLabel[day[signal.key].verdict]}`} className={`${cellBase} ${verdictFill[day[signal.key].verdict]}`} />
										))}
									</div>
								</div>
							))}
						</div>
					</div>
					<div className="text-muted mt-1 flex justify-between pl-22 text-xs tabular-nums">
						<span data-testid="strip-first">{formatLocalDay(days[0].date)}</span>
						<span data-testid="strip-last">{formatLocalDay(days[days.length - 1].date)}</span>
					</div>
					<div className="text-muted mt-3 flex flex-wrap gap-x-4 gap-y-1 text-xs">
						<Legend fill="bg-good border border-transparent" label="Green or clear" />
						<Legend fill="bg-bad border border-transparent" label="Red or fired" />
						<Legend fill="border border-hairline-strong" label="Unknown or no data" />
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
								</tr>
							</thead>
							<tbody>
								{days.map((day) => (
									<tr key={day.date}>
										<th scope="row">{formatLocalDay(day.date)}</th>
										<td>{conditionLabel[day.condition]}</td>
										<td>{verdictLabel[day.hrv.verdict]}</td>
										<td>{verdictLabel[day.sleep.verdict]}</td>
										<td>{verdictLabel[day.readiness.verdict]}</td>
										<td>{verdictLabel[day.shortSleep.verdict]}</td>
									</tr>
								))}
							</tbody>
						</table>
					</div>
				</>
			)}
		</section>
	);
}
