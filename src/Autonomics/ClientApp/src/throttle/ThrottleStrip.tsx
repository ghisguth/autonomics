import { useQuery } from "@tanstack/react-query";
import { describeError } from "../api/client";
import { throttleHistoryQuery } from "../api/queries";
import { useDateRange } from "../dateRange/useDateRange";
import { ThrottleStripView } from "./ThrottleStripView";

/** The throttle history over the date range in the URL. */
export function ThrottleStrip() {
	const { from, to } = useDateRange();
	const history = useQuery(throttleHistoryQuery(from, to));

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

	return <ThrottleStripView days={history.data} />;
}
