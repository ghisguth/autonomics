import { useQuery } from "@tanstack/react-query";
import { describeError } from "../api/client";
import { settingsQuery, throttleQuery } from "../api/queries";
import { ThrottleCardView } from "./ThrottleCardView";

/** Today's throttle with the settings behind its numbers; the card still shows when the settings cannot be read. */
export function ThrottleCard() {
	const throttle = useQuery(throttleQuery());
	const settings = useQuery(settingsQuery());

	if (throttle.isPending) {
		return <p className="text-muted text-sm">Loading the Readiness Throttle…</p>;
	}

	if (throttle.isError) {
		return (
			<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
				Throttle unavailable: {describeError(throttle.error)}
			</p>
		);
	}

	return <ThrottleCardView day={throttle.data} settings={settings.data?.throttle ?? null} />;
}
