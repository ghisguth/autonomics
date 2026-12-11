import { useRef } from "react";
import type { RunWorkoutGroupDto } from "../api/types";
import { plural } from "../format/number";
import { useEdgeFade } from "../shell/useEdgeFade";
import { verdicts, workoutLabels } from "./verdicts";

/** The id of a workout type's section, the target of its strip pill. */
export function sectionId(group: RunWorkoutGroupDto): string {
	return `runs-${group.workoutType}`;
}

/** One pill per workout type in API order: its run count and verdict dot; a pill scrolls to its section. */
export function RunStrip({ groups }: { groups: readonly RunWorkoutGroupDto[] }) {
	const row = useRef<HTMLElement>(null);
	const moreRight = useEdgeFade(row, "[data-none]", "");
	return (
		<div className="relative">
			<nav ref={row} aria-label="Workout types" className="flex w-full min-w-0 [scrollbar-width:none] gap-2 overflow-x-auto [&::-webkit-scrollbar]:hidden">
				{groups.map((group) => {
					const { label, tone } = verdicts[group.verdict];
					return (
						<button
							key={group.workoutType}
							type="button"
							onClick={() => document.getElementById(sectionId(group))?.scrollIntoView({ block: "start" })}
							className="border-hairline bg-surface text-secondary hover:text-primary focus-visible:outline-brand inline-flex h-11 shrink-0 items-center gap-2 rounded-full border px-3 text-sm whitespace-nowrap outline-none focus-visible:outline-2 sm:h-9"
						>
							<span className={tone}>
								<span aria-hidden="true" className="block h-2.5 w-2.5 rounded-full bg-current" />
								<span className="sr-only">{label}</span>
							</span>{" "}
							<span className="text-primary font-medium">{workoutLabels[group.workoutType]}</span> <span className="text-muted">{plural(group.sessions.length, "run", "runs")}</span>
						</button>
					);
				})}
			</nav>
			{moreRight && <div aria-hidden="true" data-testid="strip-more" className="from-surface pointer-events-none absolute inset-y-0 right-0 w-10 bg-linear-to-l to-transparent" />}
		</div>
	);
}
