import { useQuery } from "@tanstack/react-query";
import { useSearchParams } from "react-router";
import { dayTagsQuery, settingsQuery, wellnessQuery } from "../api/queries";
import { useDateRange } from "../dateRange/useDateRange";
import { useToday } from "../dateRange/useToday";
import { WellnessView } from "./WellnessView";
import { familyFor, metricsOf } from "./wellnessFamilies";

/** The short sleep threshold of the settings when it is a finite number, else `null` (loading, failed, or not the settings): never a guessed value. */
function shortSleepHoursOf(settings: unknown): number | null {
	const hours = (settings as { throttle?: { shortSleepHours?: unknown } } | undefined)?.throttle?.shortSleepHours;
	return typeof hours === "number" && Number.isFinite(hours) ? hours : null;
}

/** The wellness chart families and daily table for the date range and `family` in the URL. */
export function WellnessPage() {
	const { from, to } = useDateRange();
	const today = useToday();
	const [params, setParams] = useSearchParams();
	const family = familyFor(params.get("family"));
	const wellness = useQuery(wellnessQuery(from, to, family.id, metricsOf(family)));

	const settings = useQuery({ ...settingsQuery(), enabled: family.id === "sleep" });
	const dayTags = useQuery(dayTagsQuery(from, to));

	return (
		<section className="flex flex-col gap-6">
			<h1 className="sr-only">Wellness</h1>
			<WellnessView
				family={family.id}
				onFamilyChange={(id) =>
					setParams((previous) => {
						const next = new URLSearchParams(previous);
						next.set("family", id);
						return next;
					})
				}
				data={wellness.data}
				error={wellness.error}
				shortSleepHours={shortSleepHoursOf(settings.data)}
				dayTags={dayTags.data ?? []}
				today={today}
			/>
		</section>
	);
}
