import type { DigestObservationDto } from "../api/types";
import { formatShortDay } from "../format/time";

type Props = { weekStart: string | null; digest: readonly DigestObservationDto[] };

/** The digest of GET /api/weekly: each sentence verbatim, one list item each, under its week; nothing when empty. */
export function WeeklyDigest({ weekStart, digest }: Props) {
	if (digest.length === 0) {
		return null;
	}

	return (
		<section aria-labelledby="weekly-digest" className="border-hairline bg-surface rounded-lg border p-3 sm:p-4">
			<div className="flex items-baseline justify-between gap-2">
				<h2 id="weekly-digest" className="text-muted text-xs font-medium tracking-wide uppercase">
					Weekly digest
				</h2>
				{weekStart !== null && <p className="text-muted text-xs tabular-nums">week of {formatShortDay(weekStart)}</p>}
			</div>
			<ul className="mt-2 flex list-disc flex-col gap-1 pl-5 text-sm">
				{digest.map((observation) => (
					<li key={observation.topic}>{observation.text}</li>
				))}
			</ul>
		</section>
	);
}
