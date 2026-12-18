import { useRef } from "react";
import type { RunWorkoutGroupDto } from "../api/types";
import { plural } from "../format/number";
import { useEdgeFade } from "../shell/useEdgeFade";
import { sectionId, verdicts, workoutLabels } from "./verdicts";

/** One pill per comparison group in API order — a workout type or one route of a long run: its run count and verdict dot; a pill scrolls to its section. */
export function RunStrip({ groups }: { groups: readonly RunWorkoutGroupDto[] }) {
	const row = useRef<HTMLElement>(null);
	const moreRight = useEdgeFade(row, "[data-none]", "");
	return (
		<div className="relative">
			<nav ref={row} aria-label="Run groups" className="flex w-full min-w-0 [scrollbar-width:none] gap-2 overflow-x-auto [&::-webkit-scrollbar]:hidden">
				{groups.map((group, index) => {
					const { label, tone } = verdicts[group.verdict];
					return (
						<button
							key={`${group.workoutType}-${group.route ?? ""}`}
							type="button"
							onClick={() => document.getElementById(sectionId(group.workoutType, group.route, index))?.scrollIntoView({ block: "start" })}
							className="border-hairline bg-surface text-secondary hover:text-primary focus-visible:outline-brand relative inline-flex h-11 shrink-0 items-center gap-2 rounded-full border px-3 text-sm whitespace-nowrap outline-none focus-visible:outline-2 sm:h-9"
						>
							<span className={tone}>
								<span aria-hidden="true" className="block h-2.5 w-2.5 rounded-full bg-current" />
								<span className="sr-only">{label}</span>
							</span>{" "}
							<span className="text-primary font-medium">
								{workoutLabels[group.workoutType]}
								{group.route === null ? "" : ` · ${group.route}`}
							</span>{" "}
							<span className="text-muted">{plural(group.sessions.length, "run", "runs")}</span>
						</button>
					);
				})}
			</nav>
			{moreRight && <div aria-hidden="true" data-testid="strip-more" className="from-surface pointer-events-none absolute inset-y-0 right-0 w-10 bg-linear-to-l to-transparent" />}
		</div>
	);
}
