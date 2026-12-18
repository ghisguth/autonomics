import { TRAINING_WEEK_TYPES, type TrainingBlockSetting, type TrainingWeekType } from "../api/types";
import type { FieldErrors } from "./form";

/** The text in each input of one block row; dates and the wave stay text until the save, so a half-typed value survives. */
export interface CalendarDraft {
	name: string;
	startDate: string;
	endDate: string;
	retestDate: string;
	waveWeeks: string;
}

export type CalendarField = keyof CalendarDraft;

const calendarFieldKeys: readonly CalendarField[] = ["name", "startDate", "endDate", "retestDate", "waveWeeks"];

/** The form's field id and the server's error key for one block field: `trainingCalendar.blocks[1].endDate`. */
export const calendarPath = (index: number, field: CalendarField) => `trainingCalendar.blocks[${index}].${field}`;

/** The DOM id of a block's input. */
export const calendarInputId = (index: number, field: CalendarField) => `calendar-${index}-${field}`;

export const WAVE_WEEKS_HELP = "Comma-separated build, deload, push and test weeks repeating from the start date; empty uses the default 8-week wave";

const text = (value: string | null) => (value === null ? "" : value);

export function toCalendarDraft(block: TrainingBlockSetting): CalendarDraft {
	return {
		name: block.name,
		startDate: block.startDate,
		endDate: block.endDate,
		retestDate: text(block.retestDate),
		waveWeeks: block.waveWeeks === null ? "" : block.waveWeeks.join(", "),
	};
}

export const toCalendarDrafts = (blocks: readonly TrainingBlockSetting[]): CalendarDraft[] => blocks.map(toCalendarDraft);

/** A new block row: unnamed and undated until typed. */
export const blankCalendar = (): CalendarDraft => ({ name: "", startDate: "", endDate: "", retestDate: "", waveWeeks: "" });

export function calendarPristine(drafts: readonly CalendarDraft[], loaded: readonly TrainingBlockSetting[]): boolean {
	return JSON.stringify(drafts) === JSON.stringify(toCalendarDrafts(loaded));
}

const isoDay = /^\d{4}-\d{2}-\d{2}$/;

/** The blocks for the PUT body, or the errors keyed by {@link calendarPath}. The order, the ranges and the overlap are the server's to judge. */
export function toCalendarBlocks(drafts: readonly CalendarDraft[]): { blocks: TrainingBlockSetting[] } | { errors: FieldErrors } {
	const errors: FieldErrors = {};
	const parsed = drafts.map((draft, index) => ({
		name: parseName(draft.name, index, errors),
		startDate: parseDay(draft.startDate, index, "startDate", "Required", errors),
		endDate: parseDay(draft.endDate, index, "endDate", "Required", errors),
		retestDate: parseOptionalDay(draft.retestDate, index, errors),
		waveWeeks: parseWave(draft.waveWeeks, index, errors),
	}));
	if (Object.keys(errors).length > 0) {
		return { errors };
	}

	// With no field in error every required parse above returned a value; the nullability is the parser's shape, not a state.
	return {
		blocks: parsed.map((draft) => ({ name: draft.name!, startDate: draft.startDate!, endDate: draft.endDate!, retestDate: draft.retestDate, waveWeeks: draft.waveWeeks })),
	};
}

function parseName(value: string, index: number, errors: FieldErrors): string | null {
	const trimmed = value.trim();
	if (trimmed === "") {
		errors[calendarPath(index, "name")] = "Required";
		return null;
	}

	return trimmed;
}

function parseDay(value: string, index: number, field: "startDate" | "endDate" | "retestDate", empty: string, errors: FieldErrors): string | null {
	const trimmed = value.trim();
	if (trimmed === "") {
		errors[calendarPath(index, field)] = empty;
		return null;
	}

	if (!isoDay.test(trimmed)) {
		errors[calendarPath(index, field)] = "Enter a date";
		return null;
	}

	return trimmed;
}

function parseOptionalDay(value: string, index: number, errors: FieldErrors): string | null {
	return value.trim() === "" ? null : parseDay(value, index, "retestDate", "Required", errors);
}

function parseWave(value: string, index: number, errors: FieldErrors): TrainingWeekType[] | null {
	const tokens = value
		.split(",")
		.map((token) => token.trim().toLowerCase())
		.filter((token) => token !== "");
	if (tokens.length === 0) {
		return null;
	}

	const unknown = tokens.filter((token) => !(TRAINING_WEEK_TYPES as readonly string[]).includes(token));
	if (unknown.length > 0) {
		errors[calendarPath(index, "waveWeeks")] = "Enter build, deload, push or test";
		return null;
	}

	return tokens as TrainingWeekType[];
}

const calendarPathPattern = /^trainingCalendar\.blocks\[(\d+)\]\.(\w+)$/i;

/** Resolves a server error key to a block field id (case-insensitive), or null when no block row has that field. */
export function matchCalendarPath(key: string, blockCount: number): string | null {
	const match = calendarPathPattern.exec(key);
	if (match === null) {
		return null;
	}

	const index = Number(match[1]);
	const field = calendarFieldKeys.find((candidate) => candidate.toLowerCase() === match[2].toLowerCase());
	return field === undefined || index >= blockCount ? null : calendarPath(index, field);
}
