import type { BodyMeasurementDto } from "../api/types";
import { formatDecimal, formatSigned } from "../format/number";
import { formatShortDay } from "../format/time";
import { changeOver } from "./bodyChange";
import { tapeSites, type TapeSite } from "./bodyFamilies";

const NONE = "—";

/** The first value, the last value and the change of one side of a site, as text. */
function sideOf(readings: readonly BodyMeasurementDto[], key: TapeSite["keys"][number], digits: number): readonly [string, string, string] {
	const over = changeOver(readings, key);
	if (over === null) {
		return [NONE, NONE, NONE];
	}

	const first = over.change === null ? over.latest : over.latest - over.change;
	return [formatDecimal(first, digits), formatDecimal(over.latest, digits), over.change === null ? NONE : formatSigned(over.change, digits)];
}

/** The sides of a site joined as `left / right`; a site with no value on any side is one dash. */
function join(parts: readonly string[]): string {
	return parts.every((part) => part === NONE) ? NONE : parts.join(" / ");
}

function rowOf(readings: readonly BodyMeasurementDto[], site: TapeSite): readonly string[] {
	const sides = site.keys.map((key) => sideOf(readings, key, site.digits));
	return [0, 1, 2].map((column) => join(sides.map((side) => side[column])));
}

const cell = "px-2 sm:px-3 py-2 whitespace-nowrap text-right tabular-nums";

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
								<td className={cell}>{from}</td>
								<td className={cell}>{to}</td>
								<td className={cell}>{change}</td>
							</tr>
						);
					})}
				</tbody>
			</table>
		</div>
	);
}
