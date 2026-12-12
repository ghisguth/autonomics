import { useSearchParams } from "react-router";
import { RANGE_PRESETS, daysAfterFromChange, daysAfterToChange, todayIn, withCustomRange, withPreset, type DateRange, type RangePreset } from "./range";
import { useTimeZone } from "./timeZone";
import { RangeStepButton } from "./RangeStepper";
import { useRangeShift } from "./useRangeShift";
import { useDateRange } from "./useDateRange";

const CUSTOM = "custom";
const control = "border-hairline-strong bg-surface text-primary h-11 sm:h-9 rounded-md border px-2 text-sm outline-none focus-visible:outline-2 focus-visible:outline-brand";

interface RangePickerViewProps {
	range: DateRange;
	/** The latest selectable day (today, Pacific). */
	today: string;
	onPreset: (preset: RangePreset) => void;
	onDates: (from: string, to: string) => void;
	onShift: (next: DateRange) => void;
}

/** The range control: a preset select and the two dates (the API's `from=` and `to=`). */
export function RangePickerView({ range, today, onPreset, onDates, onShift }: RangePickerViewProps) {
	return (
		<div role="group" aria-label="Range" className="hidden items-center gap-2 py-1 sm:flex sm:w-auto sm:flex-nowrap">
			<RangeStepButton direction={-1} range={range} today={today} onShift={onShift} />
			<select
				aria-label="Date range"
				className={`${control} sm:w-auto`}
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
				className={`${control} min-w-0 tabular-nums`}
				value={range.from}
				max={today}
				onChange={(event) => {
					const from = event.target.value;
					if (from !== "") {
						const days = daysAfterFromChange(from, range.to);
						onDates(days.from, days.to);
					}
				}}
			/>
			<input
				type="date"
				aria-label="To"
				className={`${control} min-w-0 tabular-nums`}
				value={range.to}
				max={today}
				onChange={(event) => {
					const to = event.target.value;
					if (to !== "") {
						const days = daysAfterToChange(range.from, to);
						onDates(days.from, days.to);
					}
				}}
			/>
			<RangeStepButton direction={1} range={range} today={today} onShift={onShift} />
		</div>
	);
}

/** Reads the range from the URL and pushes every change back into it. */
export function RangePicker() {
	const [params, setParams] = useSearchParams();
	const timeZone = useTimeZone();
	const range = useDateRange();
	const today = todayIn(new Date(), timeZone);
	const onShift = useRangeShift();

	return <RangePickerView range={range} today={today} onPreset={(preset) => setParams(withPreset(params, preset))} onDates={(from, to) => setParams(withCustomRange(params, from, to))} onShift={onShift} />;
}
