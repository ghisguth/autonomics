import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { describeError } from "../api/client";
import { hypothesesQuery } from "../api/queries";
import { HypothesesView } from "./HypothesesView";

/** The 14 weekly hypothesis tests over the whole history, exactly as `GET /api/hypotheses` computed them; nothing is computed here. */
export function HypothesesPage() {
	const [h4Open, setH4Open] = useState(false);
	const hypotheses = useQuery(hypothesesQuery());

	return (
		<section className="flex flex-col gap-6">
			<h1 className="sr-only">Hypotheses</h1>
			{hypotheses.error ? (
				<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
					Hypotheses unavailable: {describeError(hypotheses.error)}
				</p>
			) : hypotheses.data === undefined ? (
				<p className="text-muted text-sm">Loading the hypothesis tests…</p>
			) : (
				<HypothesesView data={hypotheses.data} h4Open={h4Open} onToggleH4={() => setH4Open((open) => !open)} />
			)}
		</section>
	);
}
