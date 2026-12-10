import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StatusChip } from "./StatusChip";

describe("StatusChip", () => {
	it.each([
		["good", "bg-good-subtle", "text-good"],
		["caution", "bg-caution-subtle", "text-caution"],
		["bad", "bg-bad-subtle", "text-bad"],
		["neutral", "bg-surface-muted", "text-muted"],
	] as const)("paints the %s tone with its token classes and keeps the text", (tone, background, text) => {
		render(<StatusChip tone={tone}>Balanced</StatusChip>);

		expect(screen.getByText("Balanced")).toHaveClass("rounded-full", background, text);
	});
});
