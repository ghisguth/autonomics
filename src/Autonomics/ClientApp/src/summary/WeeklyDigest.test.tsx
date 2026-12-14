import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { DigestObservationDto, DigestTopic } from "../api/types";
import { WeeklyDigest } from "./WeeklyDigest";

const hrvText = "HRV averaged 55.0 ms, 10% above the previous 2 weeks (50.0 ms)";
const loadText = "Total load 150.0, 50% above the previous 4-week average (100.0).";

function observation(topic: DigestTopic, text: string): DigestObservationDto {
	return { topic, text, value: 1, baseline: 1 };
}

describe("WeeklyDigest", () => {
	it("shows each sentence verbatim as one list item, in order", () => {
		const { container } = render(<WeeklyDigest weekStart="2026-11-09" digest={[observation("hrv", hrvText), observation("load", loadText)]} />);
		const region = within(container).getByRole("region", { name: "Weekly digest" });
		expect(
			within(region)
				.getAllByRole("listitem")
				.map((li) => li.textContent),
		).toEqual([hrvText, loadText]);
	});

	it("labels the digest week", () => {
		render(<WeeklyDigest weekStart="2026-11-09" digest={[observation("hrv", hrvText)]} />);
		expect(screen.getByText("week of Nov 9")).toBeInTheDocument();
	});

	it("renders nothing for an empty digest", () => {
		const { container } = render(<WeeklyDigest weekStart="2026-11-09" digest={[]} />);
		expect(container).toBeEmptyDOMElement();
		expect(screen.queryByRole("region", { name: "Weekly digest" })).toBeNull();
	});
});
