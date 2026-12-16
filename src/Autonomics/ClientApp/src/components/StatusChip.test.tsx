import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { StatusChip } from "./StatusChip";

describe("StatusChip", () => {
	it.each([
		["good", "bg-good-subtle", "text-good"],
		["caution", "bg-caution-subtle", "text-caution"],
		["bad", "bg-bad-subtle", "text-bad"],
		["neutral", "bg-surface", "text-muted"],
	] as const)("paints the %s tone with its token classes and keeps the text", (tone, background, text) => {
		render(<StatusChip tone={tone}>Balanced</StatusChip>);

		expect(screen.getByText("Balanced")).toHaveClass("rounded-full", background, text);
	});

	it("outlines the neutral tone with the strong hairline, so it stays distinct on zebra rows", () => {
		const { rerender } = render(<StatusChip tone="neutral">Balanced</StatusChip>);
		expect(screen.getByText("Balanced")).toHaveClass("border", "border-hairline-strong", "bg-surface");

		for (const tone of ["good", "caution", "bad"] as const) {
			rerender(<StatusChip tone={tone}>Balanced</StatusChip>);
			expect(screen.getByText("Balanced")).not.toHaveClass("border");
			expect(screen.getByText("Balanced")).not.toHaveClass("border-hairline-strong");
		}
	});
});
