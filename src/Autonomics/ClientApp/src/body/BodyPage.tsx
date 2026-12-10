import { useQuery } from "@tanstack/react-query";
import { useSearchParams } from "react-router";
import { describeError } from "../api/client";
import { bodyQuery } from "../api/queries";
import { useDateRange } from "../dateRange/useDateRange";
import { BodyView } from "./BodyView";
import { bodyFamilyFor } from "./bodyFamilies";

/** The scale and tape readings for the date range and `family` in the URL; one fetch serves both tabs. */
export function BodyPage() {
	const { from, to } = useDateRange();
	const [params, setParams] = useSearchParams();
	const family = bodyFamilyFor(params.get("family"));
	const body = useQuery(bodyQuery(from, to));

	return (
		<section className="flex flex-col gap-6">
			<h1 className="text-2xl font-semibold">Body</h1>
			{body.error ? (
				<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
					Body measurements unavailable: {describeError(body.error)}
				</p>
			) : body.data === undefined ? (
				<p className="text-muted text-sm">Loading the body measurements…</p>
			) : (
				<BodyView
					family={family.id}
					onFamilyChange={(id) =>
						setParams((previous) => {
							const next = new URLSearchParams(previous);
							next.set("family", id);
							return next;
						})
					}
					readings={body.data}
				/>
			)}
		</section>
	);
}
