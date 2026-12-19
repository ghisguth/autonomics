import { useQueryClient } from "@tanstack/react-query";
import { WifiOff } from "lucide-react";
import { useEffect, useState } from "react";
import { useTimeZone } from "../dateRange/timeZone";
import { formatInstant } from "../format/time";
import { oldestObservedDataTime } from "../offline/oldestDataTime";
import { useOnlineStatus } from "../offline/useOnlineStatus";

/** Shows when the server cannot be reached, displaying the oldest fetch time among the data currently on screen. */
export function OfflineBanner() {
	const online = useOnlineStatus();
	const queryClient = useQueryClient();
	const timeZone = useTimeZone();
	const [oldestMs, setOldestMs] = useState<number | null>(() => (online ? null : oldestObservedDataTime(queryClient)));

	useEffect(() => {
		if (online) {
			return;
		}

		const refresh = () => setOldestMs(oldestObservedDataTime(queryClient));
		refresh();
		return queryClient.getQueryCache().subscribe(refresh);
	}, [online, queryClient]);

	if (online) {
		return null;
	}

	const label = oldestMs === null ? "Offline · no cached data yet" : `Offline · data from ${formatInstant(new Date(oldestMs).toISOString(), timeZone)}`;

	return (
		<section aria-label="Offline mode" className="border-hairline bg-caution-subtle border-t">
			<div role="status" className="mx-auto flex max-w-6xl items-center gap-2 px-4 py-1.5 text-sm">
				<WifiOff className="text-caution h-4 w-4 shrink-0" aria-hidden />
				<span className="text-primary">{label}</span>
			</div>
		</section>
	);
}
