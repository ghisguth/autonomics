import { Check, RefreshCw } from "lucide-react";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import { SettingsCard } from "./SettingsCard";

export interface ReprocessSectionViewProps {
	running: boolean;
	/** Disables the reprocess button while the server cannot be reached. */
	offline?: boolean;
	activityRows: number | null;
	error: string | null;
	onRun: () => void;
}

/** The manual recovery action: rebuilds the activity projections from the raw payloads after a failed reprocess or a raw-data change made outside the app. */
export function ReprocessSectionView({ running, offline = false, activityRows, error, onRun }: ReprocessSectionViewProps) {
	return (
		<SettingsCard
			as="section"
			title="Apply to activities"
			description="Rebuilds the activity projections from the raw payloads. Saving run rules or HR zone profiles reprocesses activities automatically; use this card after a failed reprocess or a raw-data change made outside the app."
		>
			<div className="flex flex-wrap items-center gap-4">
				<button
					type="button"
					disabled={running || offline}
					title={offline ? OFFLINE_TITLE : undefined}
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
		</SettingsCard>
	);
}
