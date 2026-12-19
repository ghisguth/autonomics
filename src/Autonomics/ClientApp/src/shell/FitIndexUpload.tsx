import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Upload } from "lucide-react";
import { useRef } from "react";
import { uploadFitIndexCsv } from "../api/client";
import { bodyResources } from "../api/queries";
import type { FitIndexUploadResponse } from "../api/types";
import { OFFLINE_TITLE, useOnlineStatus } from "../offline/useOnlineStatus";

/** What the status region says about a finished upload; never the local file name. */
function uploadSummary(response: FitIndexUploadResponse): string {
	const base = `Uploaded ${response.kind} CSV: ${response.readings} readings`;
	return response.alreadyStored ? `${base}, already stored` : base;
}

/** The "Upload FitIndex CSV" button, its hidden file input and a status region with the outcome. */
export function FitIndexUpload() {
	const online = useOnlineStatus();
	const queryClient = useQueryClient();
	const input = useRef<HTMLInputElement>(null);
	const upload = useMutation({
		mutationFn: uploadFitIndexCsv,
		onSuccess: () => Promise.all(bodyResources.map((resource) => queryClient.invalidateQueries({ queryKey: [resource] }))),
	});
	const message = upload.isSuccess ? uploadSummary(upload.data) : upload.isError ? `Upload failed: ${upload.error.message}` : "";

	return (
		<div className="flex items-center gap-2 max-sm:contents">
			<button
				type="button"
				aria-label="Upload FitIndex CSV"
				title={online ? "Upload FitIndex CSV" : OFFLINE_TITLE}
				disabled={!online || upload.isPending}
				className="text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-md outline-none focus-visible:outline-2 disabled:opacity-50 sm:h-9 sm:w-9"
				onClick={() => input.current?.click()}
			>
				<Upload className="h-4 w-4" aria-hidden />
			</button>
			<input
				ref={input}
				type="file"
				hidden
				accept=".csv,text/csv"
				aria-label="FitIndex CSV file"
				onChange={(event) => {
					const file = event.target.files?.[0];
					event.target.value = "";
					if (file) {
						upload.mutate(file);
					}
				}}
			/>
			<p role="status" title={message} className={`text-xs max-sm:order-last max-sm:basis-full sm:max-w-56 sm:truncate ${upload.isError ? "text-bad" : "text-muted"}`}>
				{message}
			</p>
		</div>
	);
}
