import { Check } from "lucide-react";
import { DAY_TAGS, type DayTag } from "../api/types";
import { dayTagLabel } from "../format/labels";
import { formatLocalDay } from "../format/time";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";

const chip = "inline-flex min-h-11 items-center gap-1 rounded-full border px-3 text-sm font-medium outline-none focus-visible:outline-2 focus-visible:outline-brand sm:min-h-8";
const chipOn = "border-hairline-strong bg-surface-muted text-primary";
const chipOff = "border-hairline text-secondary";
const chipHover = "hover:bg-surface-muted hover:text-primary";

/** Six toggle chips that tag one day; each tap hands the caller the tag, the caller saves the day's full set. While a save runs (`disabled`), the chips keep focus and ignore clicks, so focus never falls to the body. */
export function DayTagToggles({ date, tags, disabled, offline = false, error, onToggle }: { date: string; tags: readonly DayTag[]; disabled: boolean; offline?: boolean; error: string | null; onToggle: (tag: DayTag) => void }) {
	const inactive = disabled || offline;
	return (
		<div className="mt-2 flex flex-wrap items-center gap-2">
			<span aria-hidden="true" className="text-muted text-xs">
				Tags
			</span>
			<div role="group" aria-label={`Tags for ${formatLocalDay(date)}`} className="flex flex-wrap gap-2">
				{DAY_TAGS.map((tag) => {
					const on = tags.includes(tag);
					return (
						<button
							key={tag}
							type="button"
							aria-pressed={on}
							aria-disabled={inactive}
							title={offline ? OFFLINE_TITLE : undefined}
							onClick={() => {
								if (!inactive) {
									onToggle(tag);
								}
							}}
							className={`${chip} ${on ? chipOn : chipOff} ${inactive ? "cursor-default opacity-60" : on ? "" : chipHover}`}
						>
							{on && <Check aria-hidden className="size-3.5" />}
							{dayTagLabel(tag)}
						</button>
					);
				})}
			</div>
			{error !== null && (
				<p role="alert" className="text-bad w-full text-xs">
					{error}
				</p>
			)}
		</div>
	);
}
