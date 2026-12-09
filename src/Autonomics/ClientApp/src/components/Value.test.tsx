import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { Value } from "./Value";

describe("Value", () => {
	it("shows a real zero as a zero", () => {
		render(<Value value={0} format={(v) => v.toFixed(1)} />);

		expect(screen.getByText("0.0")).toBeInTheDocument();
	});

	it("explains a missing value with the default title", () => {
		render(<Value value={null} format={String} />);

		expect(screen.getByText("—")).toHaveAttribute("title", "No data in this range");
	});

	it("explains a missing value with the given title", () => {
		render(<Value value={null} format={String} missing="Not recorded" />);

		expect(screen.getByText("—")).toHaveAttribute("title", "Not recorded");
	});
});
