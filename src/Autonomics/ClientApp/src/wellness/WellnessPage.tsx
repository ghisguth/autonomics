import { useQuery } from "@tanstack/react-query";
import { useSearchParams } from "react-router";
import { wellnessQuery } from "../api/queries";
import { useDateRange } from "../dateRange/useDateRange";
import { WellnessView } from "./WellnessView";
import { familyFor, metricsOf } from "./wellnessFamilies";

/** The wellness chart families and daily table for the date range and `family` in the URL. */
export function WellnessPage() {
	const { from, to } = useDateRange();
	const [params, setParams] = useSearchParams();
	const family = familyFor(params.get("family"));
	const wellness = useQuery(wellnessQuery(from, to, family.id, metricsOf(family)));

	return (
		<section className="flex flex-col gap-6">
			<h1 className="text-2xl font-semibold">Wellness</h1>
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
			/>
		</section>
	);
}
