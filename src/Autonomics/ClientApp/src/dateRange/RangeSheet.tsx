import * as Dialog from "@radix-ui/react-dialog";
import { CalendarDays, X } from "lucide-react";
import { useState } from "react";
import { useSearchParams } from "react-router";
import { formatDayRange } from "../format/time";
import { RANGE_PRESETS, daysAfterFromChange, daysAfterToChange, todayIn, withCustomRange, withPreset, type DateRange, type RangePreset } from "./range";
import { useTimeZone } from "./timeZone";
import { RangeStepButton } from "./RangeStepper";
import { useRangeShift } from "./useRangeShift";
import { useDateRange } from "./useDateRange";

const field = "border-hairline-strong bg-surface text-primary h-11 w-full rounded-md border px-2 text-base tabular-nums outline-none focus-visible:outline-2 focus-visible:outline-brand";

/** What the range button shows: `Last 90 days` for a preset, `Sep 12 – Dec 10` for explicit days. */
function rangeLabel(range: DateRange): string {
	return range.preset === null ? formatDayRange(range.from, range.to) : `Last ${range.preset} days`;
}

interface RangePanelViewProps {
	range: DateRange;
	/** The latest selectable day (today, Pacific). */
	today: string;
	onPreset: (preset: RangePreset) => void;
	onDates: (from: string, to: string) => void;
}

/** The sheet's content: the presets, then From and To (the API's `range=`, `from=` and `to=`). */
export function RangePanelView({ range, today, onPreset, onDates }: RangePanelViewProps) {
	return (
		<div className="flex flex-col gap-4">
			<div className="flex flex-col gap-2">
				{RANGE_PRESETS.map((days) => (
					<button
						key={days}
						type="button"
						aria-pressed={range.preset === days}
						className={`focus-visible:outline-brand h-11 rounded-md border px-3 text-left text-sm outline-none focus-visible:outline-2 ${range.preset === days ? "border-brand text-primary bg-surface-muted font-medium" : "border-hairline-strong text-muted hover:text-primary"}`}
						onClick={() => onPreset(days)}
					>
						Last {days} days
					</button>
				))}
			</div>
			<div className="grid grid-cols-2 gap-3">
				<label className="text-muted flex flex-col gap-1 text-sm">
					From
					<input
						type="date"
						className={field}
						value={range.from}
						max={today}
						onChange={(event) => {
							if (event.target.value !== "") {
								const days = daysAfterFromChange(event.target.value, range.to);
								onDates(days.from, days.to);
							}
						}}
					/>
				</label>
				<label className="text-muted flex flex-col gap-1 text-sm">
					To
					<input
						type="date"
						className={field}
						value={range.to}
						max={today}
						onChange={(event) => {
							if (event.target.value !== "") {
								const days = daysAfterToChange(range.from, event.target.value);
								onDates(days.from, days.to);
							}
						}}
					/>
				</label>
			</div>
		</div>
	);
}

/** The range behind one button (below `sm`): a bottom sheet over the URL's range; a preset closes it, the dates apply as they change. */
export function RangeSheet() {
	const [params, setParams] = useSearchParams();
	const [open, setOpen] = useState(false);
	const timeZone = useTimeZone();
	const range = useDateRange();
	const today = todayIn(new Date(), timeZone);
	const onShift = useRangeShift();

	return (
		<div className="flex items-center gap-1">
			<RangeStepButton direction={-1} range={range} today={today} onShift={onShift} />
			<Dialog.Root open={open} onOpenChange={setOpen}>
				<Dialog.Trigger
					aria-label={`Change date range, ${rangeLabel(range)}`}
					className="text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 items-center gap-2 rounded-md px-2 text-sm tabular-nums outline-none focus-visible:outline-2"
				>
					<CalendarDays className="text-muted h-4 w-4 shrink-0" aria-hidden />
					{rangeLabel(range)}
				</Dialog.Trigger>
				<Dialog.Portal>
					<Dialog.Overlay className="bg-scrim fixed inset-0 z-50" />
					<Dialog.Content aria-describedby={undefined} className="bg-surface border-hairline text-primary fixed inset-x-0 bottom-0 z-50 flex max-h-[85vh] flex-col gap-4 overflow-y-auto rounded-t-lg border-t p-4 shadow-lg">
						<div className="flex items-center justify-between gap-2">
							<Dialog.Title className="text-lg font-semibold">Date range</Dialog.Title>
							<Dialog.Close
								aria-label="Close dialog"
								className="text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 items-center justify-center rounded-md outline-none focus-visible:outline-2"
							>
								<X className="h-4 w-4" aria-hidden />
							</Dialog.Close>
						</div>
						<RangePanelView
							range={range}
							today={today}
							onPreset={(preset) => {
								setParams(withPreset(params, preset));
								setOpen(false);
							}}
							onDates={(from, to) => setParams(withCustomRange(params, from, to))}
						/>
						<Dialog.Close className="border-hairline-strong bg-surface-muted text-primary focus-visible:outline-brand h-11 rounded-md border px-4 text-sm font-medium outline-none focus-visible:outline-2">Done</Dialog.Close>
					</Dialog.Content>
				</Dialog.Portal>
			</Dialog.Root>
			<RangeStepButton direction={1} range={range} today={today} onShift={onShift} />
		</div>
	);
}
