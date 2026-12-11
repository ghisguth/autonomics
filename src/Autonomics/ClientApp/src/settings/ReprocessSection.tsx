import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError, reprocessActivities } from "../api/client";
import { activityResources } from "../api/queries";
import { ReprocessSectionView } from "./ReprocessSectionView";

export function ReprocessSection() {
	const queryClient = useQueryClient();
	const [activityRows, setActivityRows] = useState<number | null>(null);
	const [error, setError] = useState<string | null>(null);

	const run = useMutation({
		mutationFn: () => reprocessActivities(),
		onSuccess: async (response) => {
			setActivityRows(response.activityRows ?? 0);
			await Promise.all(activityResources.map((resource) => queryClient.invalidateQueries({ queryKey: [resource] })));
		},
		onError: (failure) => {
			const reason = failure instanceof ApiError ? (failure.detail ?? failure.title ?? `HTTP ${failure.status}`) : failure.message;
			setError(`Reprocess failed: ${reason}`);
		},
	});

	const start = () => {
		setActivityRows(null);
		setError(null);
		run.mutate();
	};

	return <ReprocessSectionView running={run.isPending} activityRows={activityRows} error={error} onRun={start} />;
}
