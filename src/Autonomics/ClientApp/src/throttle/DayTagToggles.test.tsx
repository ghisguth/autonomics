import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import { DayTagToggles } from "./DayTagToggles";
import { toggleTag } from "./dayTags";

const chips = (group: HTMLElement) => within(group).getAllByRole("button");

describe("DayTagToggles", () => {
	// passes-at-base: an enabled chip keeps today's hover pair; the fix must not drop it.
	it("shows the six tags in enum order, pressed for the day's tags", () => {
		render(<DayTagToggles date="2026-10-15" tags={["illness", "race"]} disabled={false} error={null} onToggle={vi.fn()} />);

		const group = screen.getByRole("group", { name: "Tags for Thu, Oct 15" });
		expect(chips(group).map((button) => button.textContent)).toEqual(["Illness", "Travel", "Alcohol", "Injury", "Race", "Fast"]);
		expect(screen.getByRole("button", { name: "Illness" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("button", { name: "Race" })).toHaveAttribute("aria-pressed", "true");
		expect(screen.getByRole("button", { name: "Illness" })).toHaveClass("bg-surface-muted");
		expect(screen.getByRole("button", { name: "Race" })).toHaveClass("bg-surface-muted");
		for (const tag of ["Travel", "Alcohol", "Injury", "Fast"]) {
			expect(screen.getByRole("button", { name: tag })).toHaveAttribute("aria-pressed", "false");
		}
		expect(screen.getByRole("button", { name: "Travel" })).toHaveClass("hover:bg-surface-muted");
		expect(screen.getByRole("button", { name: "Illness" })).not.toHaveClass("hover:bg-surface-muted");

		for (const button of chips(group)) {
			expect(button).toHaveClass("min-h-11");
			expect(button).not.toHaveClass("bg-brand", "text-brand");
		}
	});

	it("calls onToggle with the tag", async () => {
		const onToggle = vi.fn();
		const user = userEvent.setup();
		render(<DayTagToggles date="2026-10-15" tags={[]} disabled={false} error={null} onToggle={onToggle} />);

		await user.click(screen.getByRole("button", { name: "Travel" }));

		expect(onToggle).toHaveBeenCalledTimes(1);
		expect(onToggle).toHaveBeenCalledWith("travel");
	});

	it("marks every chip aria-disabled, keeps it focusable, and shows the error", async () => {
		const onToggle = vi.fn();
		const user = userEvent.setup();
		render(<DayTagToggles date="2026-10-15" tags={[]} disabled error="Tag not saved: X" onToggle={onToggle} />);

		for (const button of chips(screen.getByRole("group", { name: "Tags for Thu, Oct 15" }))) {
			expect(button).toHaveAttribute("aria-disabled", "true");
			expect(button).not.toBeDisabled();
			expect(button).toHaveClass("opacity-60");
			expect(button).not.toHaveClass("hover:bg-surface-muted");
			expect(button).toHaveClass("cursor-default");
		}

		// The click guard enforces "pending": no tag is handed over while disabled.
		await user.click(screen.getByRole("button", { name: "Travel" }));
		expect(onToggle).not.toHaveBeenCalled();

		expect(screen.getByRole("alert")).toHaveTextContent("Tag not saved: X");
	});

	it("toggles a tag in enum order", () => {
		expect(toggleTag(["travel"], "illness")).toEqual(["illness", "travel"]);
		expect(toggleTag(["illness", "travel"], "travel")).toEqual(["illness"]);
		expect(toggleTag(["fast"], "fast")).toEqual([]);
	});

	it("marks chips aria-disabled with the offline title when offline", async () => {
		const onToggle = vi.fn();
		render(<DayTagToggles date="2026-10-15" tags={[]} disabled={false} offline error={null} onToggle={onToggle} />);

		for (const button of chips(screen.getByRole("group", { name: "Tags for Thu, Oct 15" }))) {
			expect(button).toHaveAttribute("aria-disabled", "true");
			expect(button).toHaveAttribute("title", OFFLINE_TITLE);
		}
		await userEvent.click(screen.getByRole("button", { name: "Travel" }));
		expect(onToggle).not.toHaveBeenCalled();
	});
});
