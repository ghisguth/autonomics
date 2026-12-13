import { useQuery } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { garminAuthQuery, summaryQuery } from "../api/queries";
import { addDays, MAX_RANGE_DAYS, todayIn } from "../dateRange/range";
import { useTimeZone } from "../dateRange/timeZone";
import { FitIndexUpload } from "../shell/FitIndexUpload";

/** Days the first sync reaches back: `MaxDays` in src/Autonomics/Sync/SyncWindow.cs. */
const FIRST_SYNC_DAYS = 60;

const SYNC_STEP = `The first sync starts by itself once Garmin is connected and loads the last ${FIRST_SYNC_DAYS} days; ` + "Sync now in the header starts another.";

/** What step one says about the Garmin connection: connected, no e-mail set (the banner has no Connect button), or not connected yet. */
export type GettingStartedGarmin = "connected" | "notConfigured" | "disconnected";

interface GettingStartedCardViewProps {
	garmin: GettingStartedGarmin;
	/** The FitIndex upload control, as a prop so the view renders from props alone. */
	upload: ReactNode;
}

/** What a fresh install does first, pointing at the banner instead of repeating its Connect Garmin button. */
export function GettingStartedCardView({ garmin, upload }: GettingStartedCardViewProps) {
	const step = garmin === "connected" ? "Garmin is connected." : garmin === "notConfigured" ? "Set your Garmin e-mail (see the README), then connect from the banner above." : "Connect Garmin from the banner above.";

	return (
		<section aria-labelledby="getting-started" className="border-hairline bg-surface rounded-lg border p-4">
			<h2 id="getting-started" className="text-base font-semibold">
				Getting started
			</h2>
			<p className="text-secondary mt-1 text-sm">There is no wellness data yet: the Readiness Throttle and the training snapshot fill in after the first sync.</p>
			<ol className="mt-3 flex list-decimal flex-col gap-2 pl-5 text-sm">
				<li>{step}</li>
				<li>{SYNC_STEP}</li>
				<li>
					<div className="flex flex-wrap items-center gap-x-3 gap-y-1">
						<span>Optional: upload FitIndex scale and tape CSVs with the upload button, here or in the header.</span>
						{upload}
					</div>
				</li>
			</ol>
		</section>
	);
}

/** Reads the 3660-day summary ending today (its query is invalidated after every sync and upload) and shows the card only while no day holds wellness data. */
export function GettingStartedCard() {
	const today = todayIn(new Date(), useTimeZone());
	const wellness = useQuery(summaryQuery(addDays(today, 1 - MAX_RANGE_DAYS), today));
	const auth = useQuery(garminAuthQuery());
	if (wellness.data?.daysWithData !== 0) return null; // pending, error or data: no card
	const status = auth.data?.status;
	return <GettingStartedCardView garmin={status === "connected" ? "connected" : status === "notConfigured" ? "notConfigured" : "disconnected"} upload={<FitIndexUpload />} />;
}
