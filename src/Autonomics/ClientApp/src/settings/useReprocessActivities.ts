import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError, reprocessActivities } from "../api/client";
import { invalidateActivityQueries } from "../api/queries";

export interface ReprocessOutcome {
	activityRows: number;
}

/** Reprocesses the activity projections over every date, refreshes the activity queries and keeps the outcome. */
export function useReprocessActivities() {
	const queryClient = useQueryClient();
	const [outcome, setOutcome] = useState<ReprocessOutcome | null>(null);
	const [failure, setFailure] = useState<string | null>(null);

	const mutation = useMutation({
		mutationFn: () => reprocessActivities(),
		onSuccess: async (response) => {
			setFailure(null);
			setOutcome({ activityRows: response.activityRows ?? 0 });
			await invalidateActivityQueries(queryClient);
		},
		onError: (error) => {
			setFailure(error instanceof ApiError ? (error.detail ?? error.title ?? `HTTP ${error.status}`) : error.message);
		},
	});

	const clear = () => {
		setOutcome(null);
		setFailure(null);
	};

	return {
		running: mutation.isPending,
		outcome,
		failure,
		clear,
		run: () => {
			clear();
			mutation.mutate();
		},
	};
}
