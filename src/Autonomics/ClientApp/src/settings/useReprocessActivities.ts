import { useMutation, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError, reprocessActivities, type ReprocessRange } from "../api/client";
import { activityResources } from "../api/queries";

export interface ReprocessOutcome {
	activityRows: number;
	range: ReprocessRange;
}

const allDates: ReprocessRange = { from: null, to: null };

/** Reprocesses the activity projections (every date, or one range), refreshes the activity queries and keeps the outcome. */
export function useReprocessActivities() {
	const queryClient = useQueryClient();
	const [outcome, setOutcome] = useState<ReprocessOutcome | null>(null);
	const [failure, setFailure] = useState<string | null>(null);

	const mutation = useMutation({
		mutationFn: (range: ReprocessRange) => reprocessActivities(range),
		onSuccess: async (response, range) => {
			setFailure(null);
			setOutcome({ activityRows: response.activityRows ?? 0, range });
			await Promise.all(activityResources.map((resource) => queryClient.invalidateQueries({ queryKey: [resource] })));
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
		run: (range: ReprocessRange = allDates) => {
			clear();
			mutation.mutate(range);
		},
		/** Runs the last range again, keeping the failure on screen until it succeeds. */
		retry: () => {
			if (mutation.variables !== undefined) {
				mutation.mutate(mutation.variables);
			}
		},
	};
}
