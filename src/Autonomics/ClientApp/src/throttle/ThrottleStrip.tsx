import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { describeError, saveDayTags } from "../api/client";
import { dayTagResources, dayTagsQuery, settingsQuery, throttleHistoryQuery } from "../api/queries";
import type { DayTag } from "../api/types";
import { actionLink } from "../components/linkStyles";
import { useDateRange } from "../dateRange/useDateRange";
import { formatLocalDay } from "../format/time";
import { DayTagToggles } from "./DayTagToggles";
import { toggleTag } from "./dayTags";
import { ThrottleCardView } from "./ThrottleCardView";
import { ThrottleStripView } from "./ThrottleStripView";

/** The throttle history over the date range in the URL; a tapped day previews its card above the strip. */
export function ThrottleStrip() {
	const { from, to } = useDateRange();
	const history = useQuery(throttleHistoryQuery(from, to));
	const settings = useQuery(settingsQuery());
	const dayTags = useQuery(dayTagsQuery(from, to));
	const queryClient = useQueryClient();
	const save = useMutation({
		mutationFn: ({ date, tags }: { date: string; tags: DayTag[] }) => saveDayTags(date, tags),
		onSuccess: () => Promise.all(dayTagResources.map((resource) => queryClient.invalidateQueries({ queryKey: [resource] }))),
	});
	const [selectedDate, setSelectedDate] = useState<string | null>(null);
	/** Selects a day, or none: a failed save's error belongs to the day its PUT was made for, so it shows only under that day; a running save is kept, so the chips stay disabled until it ends. */
	const selectDay = (date: string | null) => {
		setSelectedDate(date);
	};

	if (history.isPending) {
		return <p className="text-muted text-sm">Loading the throttle history…</p>;
	}

	if (history.isError) {
		return (
			<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
				Throttle history unavailable: {describeError(history.error)}
			</p>
		);
	}

	// A selection whose date leaves the loaded range stops matching, so the preview disappears with no effect.
	const selected = history.data.find((day) => day.date === selectedDate) ?? null;
	const tagsOf = (date: string): readonly DayTag[] => dayTags.data?.find((day) => day.date === date)?.tags ?? [];
	const tagError = dayTags.isError ? `Tags unavailable: ${describeError(dayTags.error)}` : save.isError && save.variables?.date === selectedDate ? `Tag not saved: ${describeError(save.error)}` : null;

	return (
		<ThrottleStripView days={history.data} selectedDate={selectedDate} onSelectDay={selectDay} tags={dayTags.data ?? []}>
			{selected !== null && (
				<>
					<div className="mt-3 flex flex-wrap items-center gap-x-3 gap-y-1">
						<p className="text-secondary text-sm">Viewing {formatLocalDay(selected.date)}</p>
						<button type="button" onClick={() => selectDay(null)} className={`${actionLink} min-h-11 px-1`}>
							Back to today
						</button>
					</div>
					<DayTagToggles
						date={selected.date}
						tags={tagsOf(selected.date)}
						disabled={dayTags.isPending || dayTags.isError || save.isPending}
						error={tagError}
						onToggle={(tag) => save.mutate({ date: selected.date, tags: toggleTag(tagsOf(selected.date), tag) })}
					/>
					<div className="mt-2">
						<ThrottleCardView day={selected} settings={settings.data?.throttle ?? null} />
					</div>
				</>
			)}
		</ThrottleStripView>
	);
}
