import { Check, RefreshCw } from "lucide-react";

export interface ReprocessSectionViewProps {
	running: boolean;
	activityRows: number | null;
	error: string | null;
	onRun: () => void;
}

/** The action that applies new HR zones and run rules: rebuilds the activity projections from the raw payloads. */
export function ReprocessSectionView({ running, activityRows, error, onRun }: ReprocessSectionViewProps) {
	return (
		<section aria-labelledby="reprocess-heading" className="border-hairline bg-surface flex flex-col gap-4 rounded-lg border p-4">
			<h2 id="reprocess-heading" className="text-lg font-semibold">
				Apply to activities
			</h2>
			<p className="text-muted text-sm">New HR zone profiles and run-classification rules take effect on activities at the next reprocess.</p>
			<div className="flex flex-wrap items-center gap-4">
				<button
					type="button"
					disabled={running}
					onClick={onRun}
					className="border-hairline-strong bg-surface text-primary inline-flex h-11 items-center gap-2 rounded-md border px-4 text-sm font-medium disabled:cursor-not-allowed disabled:opacity-50"
				>
					<RefreshCw aria-hidden className="size-4" />
					{running ? "Reprocessing…" : "Reprocess activities"}
				</button>
				{activityRows !== null && (
					<p role="status" className="text-good inline-flex items-center gap-1 text-sm tabular-nums">
						<Check aria-hidden className="size-4" />
						Reprocessed {activityRows} activities
					</p>
				)}
				{error !== null && (
					<p role="alert" className="text-bad text-sm">
						{error}
					</p>
				)}
			</div>
		</section>
	);
}
