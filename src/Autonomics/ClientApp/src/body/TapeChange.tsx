import type { BodyMeasurementDto } from "../api/types";
import { formatDecimal, formatSigned } from "../format/number";
import { formatShortDay } from "../format/time";
import { changeOver } from "./bodyChange";
import { tapeSites, type TapeSite } from "./bodyFamilies";

const NONE = "—";

/** One cell of the table: its text and the day of the reading it shows, `null` for a dash. */
interface Cell {
	readonly text: string;
	readonly day: string | null;
}

const dash: Cell = { text: NONE, day: null };

/** The first value, the last value and the change of one side of a site. The first needs two readings with a value, or it is the last under another header. */
function sideOf(readings: readonly BodyMeasurementDto[], key: TapeSite["keys"][number], digits: number): readonly [Cell, Cell, Cell] {
	const over = changeOver(readings, key);
	if (over === null) {
		return [dash, dash, dash];
	}

	const last: Cell = { text: formatDecimal(over.latest, digits), day: over.latestDate };
	if (over.change === null) {
		return [dash, last, dash];
	}

	return [{ text: formatDecimal(over.latest - over.change, digits), day: over.startDate }, last, { text: formatSigned(over.change, digits), day: null }];
}

/** The sides of a site as one cell; a site with no value on any side is one dash. */
function join(parts: readonly Cell[]): readonly Cell[] {
	return parts.every((part) => part.text === NONE) ? [dash] : parts;
}

function rowOf(readings: readonly BodyMeasurementDto[], site: TapeSite): readonly (readonly Cell[])[] {
	const sides = site.keys.map((key) => sideOf(readings, key, site.digits));
	return [0, 1, 2].map((column) => join(sides.map((side) => side[column])));
}

const cell = "px-2 sm:px-3 py-2 whitespace-nowrap text-right tabular-nums";

/** The sides of a cell as `left / right`, each followed by its own day when that is not the day of the column header. */
function ValueCell({ sides, headerDay }: { sides: readonly Cell[]; headerDay: string | null }) {
	return (
		<td className={cell}>
			{sides.map((side, index) => (
				<span key={index}>
					{index > 0 && " / "}
					{side.text}
					{side.day !== null && side.day !== headerDay && <span className="text-faint ml-1 text-xs">{formatShortDay(side.day)}</span>}
				</span>
			))}
		</td>
	);
}

function DateHeader({ label, day }: { label: string; day: string }) {
	return (
		<th scope="col" className="bg-surface text-muted px-2 py-2 text-right font-medium whitespace-nowrap sm:px-3">
			{label}
			<span className="text-faint block text-xs font-normal">{formatShortDay(day)}</span>
		</th>
	);
}

interface TapeChangeProps {
	/** Every tape reading of the range, in API order; at least one. */
	readings: readonly BodyMeasurementDto[];
}

/** The first and last tape value and the change of every site over a range of one or two readings, in place of ten charts of one or two dots. */
export function TapeChange({ readings }: TapeChangeProps) {
	const first = readings[0];
	const last = readings[readings.length - 1];
	return (
		<div className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
			<table aria-label="Tape change" className="w-full text-xs sm:text-sm">
				<thead>
					<tr>
						<th scope="col" className="bg-surface text-muted px-2 py-2 text-left font-medium whitespace-nowrap sm:px-3">
							Site
						</th>
						<DateHeader label="First" day={first.date} />
						<DateHeader label="Last" day={last.date} />
						<th scope="col" className="bg-surface text-muted px-2 py-2 text-right font-medium whitespace-nowrap sm:px-3">
							Change
						</th>
					</tr>
				</thead>
				<tbody>
					{tapeSites.map((site) => {
						const [from, to, change] = rowOf(readings, site);
						return (
							<tr key={site.title} className="border-hairline bg-surface border-t">
								<th scope="row" className="px-2 py-2 text-left font-normal sm:px-3 sm:whitespace-nowrap">
									{site.title}
								</th>
								<ValueCell sides={from} headerDay={first.date} />
								<ValueCell sides={to} headerDay={last.date} />
								<ValueCell sides={change} headerDay={null} />
							</tr>
						);
					})}
				</tbody>
			</table>
		</div>
	);
}
