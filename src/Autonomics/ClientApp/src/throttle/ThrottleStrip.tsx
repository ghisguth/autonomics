import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { describeError } from "../api/client";
import { settingsQuery, throttleHistoryQuery } from "../api/queries";
import { useDateRange } from "../dateRange/useDateRange";
import { formatLocalDay } from "../format/time";
import { ThrottleCardView } from "./ThrottleCardView";
import { ThrottleStripView } from "./ThrottleStripView";

/** The throttle history over the date range in the URL; a tapped day previews its card above the strip. */
export function ThrottleStrip() {
	const { from, to } = useDateRange();
	const history = useQuery(throttleHistoryQuery(from, to));
	const settings = useQuery(settingsQuery());
	const [selectedDate, setSelectedDate] = useState<string | null>(null);

	if (history.isPending) {
		return <p className="text-muted text-sm">Loading the throttle history…</p>;
	}

	if (history.isError) {
		return (
			<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
				Throttle history unavailable: {describeError(history.error)}
			</p>
		);
	}

	// A selection whose date leaves the loaded range stops matching, so the preview disappears with no effect.
	const selected = history.data.find((day) => day.date === selectedDate) ?? null;

	return (
		<ThrottleStripView days={history.data} selectedDate={selectedDate} onSelectDay={setSelectedDate}>
			{selected !== null && (
				<>
					<div className="mt-3 flex flex-wrap items-center gap-x-3 gap-y-1">
						<p className="text-secondary text-sm">Viewing {formatLocalDay(selected.date)}</p>
						<button type="button" onClick={() => setSelectedDate(null)} className="text-brand focus-visible:outline-brand inline-flex min-h-11 items-center rounded px-1 text-sm whitespace-nowrap hover:underline">
							Back to today
						</button>
					</div>
					<div className="mt-2">
						<ThrottleCardView day={selected} settings={settings.data?.throttle ?? null} />
					</div>
				</>
			)}
		</ThrottleStripView>
	);
}
