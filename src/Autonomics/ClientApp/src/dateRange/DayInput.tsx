import { useState } from "react";
import { MIN_DAY, isPickableDay } from "./range";

interface DayInputProps {
	/** The day in the URL, `YYYY-MM-DD`. */
	value: string;
	/** The latest selectable day; a typed day after it stays a draft. */
	today: string;
	className: string;
	"aria-label"?: string;
	onCommit: (day: string) => void;
}

/**
 * A `<input type="date">` that keeps what the user types until it is a whole, pickable day: an unfinished date
 * (while a year is typed) is a draft and the URL is untouched; the draft is dropped on blur. The field shows the
 * exact string the browser last emitted while a draft is held, so year-segment editing is not reset.
 */
export function DayInput({ value, today, className, "aria-label": ariaLabel, onCommit }: DayInputProps) {
	const [draft, setDraft] = useState<string | null>(null);
	return (
		<input
			type="date"
			aria-label={ariaLabel}
			className={className}
			value={draft ?? value}
			min={MIN_DAY}
			max={today}
			onChange={(event) => {
				const day = event.target.value;
				if (isPickableDay(day, today)) {
					setDraft(null);
					onCommit(day);
				} else {
					setDraft(day);
				}
			}}
			onBlur={() => setDraft(null)}
		/>
	);
}
