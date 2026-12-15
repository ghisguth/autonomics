import type { DayTagsDto } from "../../src/api/types";

/** `GET /api/day-tags?from=&to=` over `defaultRange`: invented tags, never local data. */
export const dayTags: DayTagsDto[] = [
	{ date: "2026-10-10", tags: ["travel"] },
	{ date: "2026-10-11", tags: ["travel"] },
	{ date: "2026-10-24", tags: ["alcohol"] },
	{ date: "2026-11-02", tags: ["illness"] },
	{ date: "2026-11-03", tags: ["illness"] },
	{ date: "2026-11-04", tags: ["illness", "fast"] },
	{ date: "2026-11-14", tags: ["race"] },
];
