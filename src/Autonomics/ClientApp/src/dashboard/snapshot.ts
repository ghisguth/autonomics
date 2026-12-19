import type { DailyWellnessDto, RunComparisonsResponse, StrengthResponse, Vo2TrendDto } from "../api/types";
import type { Tone } from "../format/labels";
import { formatKm, plural } from "../format/number";
import { addDays } from "../dateRange/range";
import { loadCategories } from "../wellness/loadCategories";
import { phaseLabel, phaseTone } from "../wellness/phaseBands";

/** The day columns the tiles read from `GET /api/wellness`: one list, so the request and the fixture route cannot drift apart. */
export const SNAPSHOT_METRICS = [
	"vo2Max",
	"loadAerobicLow",
	"loadAerobicHigh",
	"loadAnaerobic",
	"loadAerobicLowTargetMin",
	"loadAerobicLowTargetMax",
	"loadAerobicHighTargetMin",
	"loadAerobicHighTargetMax",
	"loadAnaerobicTargetMin",
	"loadAnaerobicTargetMax",
	"loadBalanceFeedback",
	"acuteLoad",
	"chronicLoad",
	"acwr",
	"acwrStatus",
	"acuteLoadOptimalMin",
	"acuteLoadOptimalMax",
	"steps",
	"stepGoal",
] as const satisfies readonly (keyof DailyWellnessDto)[];

/** The wellness cache id of the Dashboard; a family id would share another page's entry and its metrics. */
export const SNAPSHOT_FAMILY = "dashboard";

/** Days of wellness the tiles look back over, the range end included. */
export const WELLNESS_DAYS = 90;
const ACUTE_DAYS = 28;
const WEEK_DAYS = 7;

export interface DayWindow {
	readonly from: string;
	readonly to: string;
}

export interface SnapshotWindows {
	/** The wellness read and the VO2 sparkline. */
	readonly wellness: DayWindow;
	/** The acute load sparkline. */
	readonly acute: DayWindow;
	/** The last 7 days. */
	readonly week: DayWindow;
	/** The runs and strength reads: the earlier of the range start and the week start, so a 90-day range is the pages' own read. */
	readonly activity: DayWindow;
}

/** Every span ends on the range end `to`, whatever the range length; days are only ever added to a `YYYY-MM-DD` day. */
export function snapshotWindows(range: DayWindow): SnapshotWindows {
	const week = { from: addDays(range.to, 1 - WEEK_DAYS), to: range.to };
	return {
		wellness: { from: addDays(range.to, 1 - WELLNESS_DAYS), to: range.to },
		acute: { from: addDays(range.to, 1 - ACUTE_DAYS), to: range.to },
		week,
		activity: { from: range.from < week.from ? range.from : week.from, to: range.to },
	};
}

/** The latest day (by date) for which `pick` finds something, with what it found. */
function latest<T>(days: readonly DailyWellnessDto[], pick: (day: DailyWellnessDto) => T | null): { day: DailyWellnessDto; found: T } | null {
	let best: { day: DailyWellnessDto; found: T } | null = null;
	for (const day of days) {
		const found = pick(day);
		if (found !== null && (best === null || day.date > best.day.date)) {
			best = { day, found };
		}
	}

	return best;
}

export interface Vo2Snapshot {
	readonly value: number;
	readonly date: string;
	/** The phase that holds the latest trend day, in the tone of its kind; `null` without a trend or a phase around that day. */
	readonly phase: { readonly tone: Tone; readonly label: string } | null;
}

/** The latest measured VO2 max and the phase the trend is in. */
export function vo2Snapshot(days: readonly DailyWellnessDto[], trend: Vo2TrendDto | null): Vo2Snapshot | null {
	const measured = latest(days, (day) => day.vo2Max);
	if (measured === null) {
		return null;
	}

	const trendEnd = trend === null || trend.days.length === 0 ? null : trend.days.reduce((end, day) => (day.date > end ? day.date : end), trend.days[0].date);
	const phase = trend === null || trendEnd === null ? undefined : trend.phases.find((candidate) => candidate.start <= trendEnd && trendEnd <= candidate.end);
	return { value: measured.found, date: measured.day.date, phase: phase === undefined ? null : { tone: phaseTone(phase.kind), label: phaseLabel(phase.kind) } };
}

export interface LoadBar {
	readonly label: string;
	readonly value: number;
	/** Garmin's target, or `null` when either end is missing. */
	readonly target: { readonly min: number; readonly max: number } | null;
	/** The value the full track stands for. */
	readonly scale: number;
	/** The category's fill class: the bar is always in its category's colour. */
	readonly fill: string;
}

/** The scale ends 10 % above the largest number, so no fill or target touches the end of the track. */
const LOAD_FOCUS_HEADROOM = 1.1;

/** Shared scale for a day's load-focus bars: 10 % above the largest value or target maximum (missing maxes count as 0), or `1` when none is positive. */
export function loadFocusScale(entries: readonly { readonly value: number; readonly targetMax: number | null }[]): number {
	const largest = entries.length === 0 ? 0 : Math.max(...entries.flatMap((entry) => [entry.value, entry.targetMax ?? 0]));
	return largest > 0 ? LOAD_FOCUS_HEADROOM * largest : 1;
}

export interface LoadFocus {
	/** Garmin's code of the latest day that has one, or `null`. */
	readonly feedback: string | null;
	/** The day of the bars. */
	readonly date: string | null;
	readonly bars: readonly LoadBar[];
}

/** The feedback of the latest day that has one and the three bars of the latest day that has a load; `null` when there is neither. */
export function loadFocus(days: readonly DailyWellnessDto[]): LoadFocus | null {
	const feedback = latest(days, (day) => day.loadBalanceFeedback);
	const loaded = latest(days, (day) => ((day.loadAerobicLow ?? day.loadAerobicHigh ?? day.loadAnaerobic) === null ? null : day));
	if (feedback === null && loaded === null) {
		return null;
	}

	const row = loaded?.found;
	const entries =
		row === undefined
			? []
			: loadCategories.flatMap((c) => {
					const value = row[c.value];
					if (value === null) {
						return [];
					}

					const min = row[c.min];
					const max = row[c.max];
					return [{ category: c, value, target: min === null || max === null ? null : { min, max } }];
				});
	const scale = loadFocusScale(entries.map((entry) => ({ value: entry.value, targetMax: entry.target?.max ?? null })));
	const bars: LoadBar[] = entries.map(({ category, value, target }) => ({ label: category.label, value, target, scale, fill: category.fill }));
	return { feedback: feedback?.found ?? null, date: row?.date ?? null, bars };
}

export interface AcuteSnapshot {
	readonly date: string;
	readonly acute: number;
	readonly chronic: number | null;
	readonly acwr: number | null;
	readonly status: string | null;
}

/** The latest day that has an acute load, with that day's chronic load, ACWR and Garmin's status. */
export function acuteSnapshot(days: readonly DailyWellnessDto[]): AcuteSnapshot | null {
	const found = latest(days, (day) => day.acuteLoad);
	return found === null ? null : { date: found.day.date, acute: found.found, chronic: found.day.chronicLoad, acwr: found.day.acwr, status: found.day.acwrStatus };
}

const inWindow = (date: string, span: DayWindow) => date >= span.from && date <= span.to;

export interface StepsDay {
	readonly date: string;
	readonly steps: number | null;
	readonly stepGoal: number | null;
	/** `true` met, `false` missed, `null` unjudged: no steps, no goal, or a goal that is not positive. */
	readonly met: boolean | null;
}

export interface StepsCompliance {
	readonly met: number;
	readonly judged: number;
	/** Every day of the span in date order, judged or not. */
	readonly days: readonly StepsDay[];
	/** The latest judged day, with its two numbers: the steps and goal the tile's last line quotes. */
	readonly latest: StepsDay & { readonly steps: number; readonly stepGoal: number };
}

/** Each day of the span against its own Garmin goal, never another day's; `null` when no day has a verdict. */
export function stepsCompliance(days: readonly DailyWellnessDto[], span: DayWindow): StepsCompliance | null {
	const judgements: StepsDay[] = days
		.filter((day) => inWindow(day.date, span))
		.sort((left, right) => (left.date < right.date ? -1 : 1))
		.map(({ date, steps, stepGoal }) => ({ date, steps, stepGoal, met: steps !== null && stepGoal !== null && stepGoal > 0 ? steps >= stepGoal : null }));
	let met = 0;
	let judged = 0;
	let latest: StepsCompliance["latest"] | null = null;
	for (const day of judgements) {
		if (day.met === null || day.steps === null || day.stepGoal === null) {
			continue;
		}

		judged += 1;
		if (day.met) {
			met += 1;
		}

		// Date order above: the last judged day walked is the latest.
		latest = { ...day, steps: day.steps, stepGoal: day.stepGoal };
	}

	if (latest === null) {
		return null;
	}

	return { met, judged, days: judgements, latest };
}

/** The sum of the numbers that exist, or `null` when none does (a sum of nothing is no value, never 0). */
function sumOf(values: readonly (number | null)[]): number | null {
	const present = values.filter((value): value is number => value !== null);
	return present.length === 0 ? null : present.reduce((sum, value) => sum + value, 0);
}

/** The runs of the runs route (those with a workout type) inside the span: their count and summed distance. */
export function runsInWindow(response: RunComparisonsResponse, span: DayWindow): { count: number; km: number | null } {
	const sessions = response.groups.flatMap((group) => group.sessions).filter((session) => inWindow(session.date, span));
	return { count: sessions.length, km: sumOf(sessions.map((session) => session.distanceKm)) };
}

/** The strength sessions inside the span: their count and summed sets (a session without sets is skipped). */
export function strengthInWindow(response: StrengthResponse, span: DayWindow): { count: number; sets: number | null } {
	const sessions = response.routines.flatMap((routine) => routine.sessions).filter((session) => inWindow(session.date, span));
	return { count: sessions.length, sets: sumOf(sessions.map((session) => session.sets)) };
}

export interface DayActivity {
	readonly name: string;
	readonly detail: string | null;
}

/**
 * The activities of one day from the runs and strength reads (a missing half is skipped): a run by its workout rule, else `Run`, with its distance; a strength session by its routine, which is
 * its name, with its sets. Swims and other activities are not in these reads.
 */
export function activitiesOn(runs: RunComparisonsResponse | undefined, strength: StrengthResponse | undefined, day: string): DayActivity[] {
	const ran = (runs?.groups ?? []).flatMap((group) => group.sessions).filter((session) => session.date === day);
	const lifted = (strength?.routines ?? []).flatMap((routine) => routine.sessions.filter((session) => session.date === day).map((session) => ({ routine: routine.routine, session })));
	return [
		...ran.map((session) => ({ name: session.workoutRule ?? "Run", detail: session.distanceKm === null ? null : formatKm(session.distanceKm) })),
		...lifted.map(({ routine, session }) => ({ name: routine, detail: session.sets === null ? null : plural(session.sets, "set", "sets") })),
	];
}
