import { ChevronLeft, ChevronRight } from "lucide-react";
import { shiftRange, type DateRange } from "./range";

const button =
	"text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-md outline-none focus-visible:outline-2 disabled:pointer-events-none disabled:opacity-40 sm:h-9 sm:w-9";

interface RangeStepViewProps {
	range: DateRange;
	/** The latest selectable day (today, Pacific). */
	today: string;
	onShift: (next: DateRange) => void;
}

/** The Previous period or Next period button; Next is disabled once the range ends today. */
export function RangeStepButton({ range, today, onShift, direction }: RangeStepViewProps & { direction: -1 | 1 }) {
	const Icon = direction < 0 ? ChevronLeft : ChevronRight;
	return (
		<button type="button" aria-label={direction < 0 ? "Previous period" : "Next period"} className={button} disabled={direction > 0 && range.to >= today} onClick={() => onShift(shiftRange(range, direction, today))}>
			<Icon className="h-4 w-4" aria-hidden />
		</button>
	);
}
