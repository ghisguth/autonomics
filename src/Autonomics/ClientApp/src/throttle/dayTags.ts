import { DAY_TAGS, type DayTag } from "../api/types";

/** The day's tags with `tag` switched; always in enum order. */
export function toggleTag(current: readonly DayTag[], tag: DayTag): DayTag[] {
	return current.includes(tag) ? current.filter((t) => t !== tag) : DAY_TAGS.filter((t) => t === tag || current.includes(t));
}
