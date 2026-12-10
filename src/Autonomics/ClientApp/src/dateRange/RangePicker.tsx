import { useSearchParams } from "react-router";
import { RANGE_PRESETS, todayIn, withCustomRange, withPreset, type DateRange, type RangePreset } from "./range";
import { useDateRange } from "./useDateRange";

const CUSTOM = "custom";
const control = "border-hairline-strong bg-surface text-primary h-11 sm:h-9 rounded-md border px-2 text-sm";

interface RangePickerViewProps {
	range: DateRange;
	/** The latest selectable day (today, Pacific). */
	today: string;
	onPreset: (preset: RangePreset) => void;
	onDates: (from: string, to: string) => void;
}

/** The range control: a preset select and the two dates (the API's `from=` and `to=`). */
export function RangePickerView({ range, today, onPreset, onDates }: RangePickerViewProps) {
	return (
		<div role="group" aria-label="Range" className="flex w-full flex-wrap items-center gap-2 py-1 sm:w-auto sm:flex-nowrap">
			<select
				aria-label="Date range"
				className={`${control} w-full sm:w-auto`}
				value={range.preset === null ? CUSTOM : String(range.preset)}
				onChange={(event) => {
					if (event.target.value !== CUSTOM) {
						onPreset(Number(event.target.value) as RangePreset);
					}
				}}
			>
				{RANGE_PRESETS.map((days) => (
					<option key={days} value={days}>
						Last {days} days
					</option>
				))}
				{range.preset === null && <option value={CUSTOM}>Custom range</option>}
			</select>
			<input
				type="date"
				aria-label="From"
				className={`${control} min-w-0 flex-1 tabular-nums sm:flex-none`}
				value={range.from}
				max={today}
				onChange={(event) => {
					const from = event.target.value;
					if (from !== "") {
						onDates(from, from > range.to ? from : range.to);
					}
				}}
			/>
			<input
				type="date"
				aria-label="To"
				className={`${control} min-w-0 flex-1 tabular-nums sm:flex-none`}
				value={range.to}
				max={today}
				onChange={(event) => {
					const to = event.target.value;
					if (to !== "") {
						onDates(to < range.from ? to : range.from, to);
					}
				}}
			/>
		</div>
	);
}

/** Reads the range from the URL and pushes every change back into it. */
export function RangePicker() {
	const [params, setParams] = useSearchParams();
	const range = useDateRange();
	const today = todayIn(new Date());

	return <RangePickerView range={range} today={today} onPreset={(preset) => setParams(withPreset(params, preset))} onDates={(from, to) => setParams(withCustomRange(params, from, to))} />;
}
