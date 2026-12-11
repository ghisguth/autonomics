import { formatDecimal, formatGrouped } from "../../format/number";

/** Decimals of a chart unit on the y axis and in the header value; an unknown unit gets one. */
const unitDecimals: Readonly<Record<string, number>> = {
	kg: 1,
	"%": 1,
	bpm: 0,
	steps: 0,
	load: 0,
	ratio: 2,
	score: 0,
	points: 0,
	mmHg: 0,
	min: 0,
	kcal: 0,
	ml: 0,
	ms: 0,
	km: 1,
	cm: 1,
	h: 1,
	brpm: 1,
	"ml/kg/min": 1,
};
const UNKNOWN_DECIMALS = 1;
const GROUP_FROM = 10_000;

export function decimalsOf(unit: string): number {
	return unitDecimals[unit] ?? UNKNOWN_DECIMALS;
}

/** A value for the header: fixed decimals, thousands grouped from 10,000 (`12,345`, `12,345.7`). */
export function formatHeaderValue(value: number, digits: number): string {
	return Math.abs(value) >= GROUP_FROM ? formatGrouped(value, digits) : formatDecimal(value, digits);
}

/** A y tick: fixed decimals, `10k` and `12.5k` from 10,000 (at most two decimals of the thousands, none trailing). */
export function formatTick(value: number, digits: number): string {
	return Math.abs(value) >= GROUP_FROM ? `${Number((value / 1000).toFixed(2))}k` : formatDecimal(value, digits);
}
