import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import { ReprocessSectionView } from "./ReprocessSectionView";

describe("ReprocessSectionView", () => {
	it("enables the button online and disables it with the offline title when offline", () => {
		const { rerender } = render(<ReprocessSectionView running={false} offline={false} activityRows={null} error={null} onRun={vi.fn()} />);

		expect(screen.getByRole("button", { name: "Reprocess activities" })).toBeEnabled();

		rerender(<ReprocessSectionView running={false} offline activityRows={null} error={null} onRun={vi.fn()} />);

		const button = screen.getByRole("button", { name: "Reprocess activities" });
		expect(button).toBeDisabled();
		expect(button).toHaveAttribute("title", OFFLINE_TITLE);
	});
});
