import { RotateCcw, Save } from "lucide-react";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";

export interface SaveBarProps {
	saving: boolean;
	/** Disables Save while the server cannot be reached; Discard stays enabled. */
	offline?: boolean;
	error: string | null;
	/** The `id` of the form the Save button submits. */
	formId: string;
	onDiscard: () => void;
}

const focus = "outline-none focus-visible:outline-2 focus-visible:outline-brand";

/** The unsaved-changes bar: sticky at the bottom of the page in normal flow, so it never covers the last card. */
export function SaveBar({ saving, offline = false, error, formId, onDiscard }: SaveBarProps) {
	return (
		<div role="region" aria-label="Unsaved changes" className="border-hairline bg-surface sticky bottom-0 z-30 -mx-4 flex flex-wrap items-center gap-x-4 gap-y-2 border-t px-4 py-3">
			<p className="text-secondary text-sm font-medium">Unsaved changes</p>
			{error !== null && (
				<p role="alert" className="text-bad text-sm">
					{error}
				</p>
			)}
			<div className="ml-auto flex gap-2">
				<button
					type="button"
					disabled={saving}
					onClick={onDiscard}
					className={`border-hairline-strong bg-surface text-primary inline-flex h-11 items-center gap-2 rounded-md border px-4 text-sm font-medium disabled:cursor-not-allowed disabled:opacity-50 ${focus}`}
				>
					<RotateCcw aria-hidden className="size-4" />
					Discard
				</button>
				<button
					type="submit"
					form={formId}
					disabled={saving || offline}
					title={offline ? OFFLINE_TITLE : undefined}
					className={`bg-brand text-background inline-flex h-11 items-center gap-2 rounded-md px-4 text-sm font-medium disabled:cursor-not-allowed disabled:opacity-50 ${focus}`}
				>
					<Save aria-hidden className="size-4" />
					{saving ? "Saving…" : "Save"}
				</button>
			</div>
		</div>
	);
}
