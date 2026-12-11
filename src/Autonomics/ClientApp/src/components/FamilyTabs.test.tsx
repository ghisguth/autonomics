import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { FamilyTabs } from "./FamilyTabs";

const tabs = [
	{ id: "load", label: "Load" },
	{ id: "sleep", label: "Sleep" },
	{ id: "vitals", label: "Vitals" },
];

function renderTabs(value: string) {
	return render(<FamilyTabs label="Family" tabs={tabs} value={value} onChange={() => undefined} />);
}

describe("FamilyTabs", () => {
	afterEach(() => vi.restoreAllMocks());

	it("is one scrolling row that never wraps", () => {
		renderTabs("load");

		const group = screen.getByRole("group", { name: "Family" });
		expect(group).toHaveClass("overflow-x-auto", "flex-nowrap");
		expect(group).not.toHaveClass("flex-wrap");
		expect(screen.getByRole("button", { name: "Sleep" })).toHaveClass("h-11", "shrink-0", "whitespace-nowrap");
	});

	it("draws its focus ring on keyboard focus only", () => {
		renderTabs("load");

		expect(screen.getByRole("button", { name: "Sleep" })).toHaveClass("outline-none", "focus-visible:outline-2", "focus-visible:outline-brand");
	});

	it("scrolls the pressed tab into view on mount and when the value changes", () => {
		const view = renderTabs("sleep");
		const scroll = vi.mocked(Element.prototype.scrollIntoView);
		scroll.mockClear();
		view.unmount();
		renderTabs("sleep");

		expect(scroll).toHaveBeenCalledTimes(1);
		expect(scroll.mock.contexts[0]).toBe(screen.getByRole("button", { name: "Sleep" }));

		const again = render(<FamilyTabs label="Other" tabs={tabs} value="load" onChange={() => undefined} />);
		scroll.mockClear();
		again.rerender(<FamilyTabs label="Other" tabs={tabs} value="vitals" onChange={() => undefined} />);

		expect(scroll).toHaveBeenCalledTimes(1);
		expect(scroll.mock.contexts[0]).toBe(screen.getAllByRole("button", { name: "Vitals" }).at(-1));
	});

	describe("scroll cue", () => {
		const layout = (scrollLeft: number) => {
			vi.spyOn(HTMLElement.prototype, "scrollWidth", "get").mockReturnValue(545);
			vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(343);
			vi.spyOn(HTMLElement.prototype, "scrollLeft", "get").mockReturnValue(scrollLeft);
		};

		it("shows a fade while tabs are cut off and drops it at the end", () => {
			layout(0);
			renderTabs("load");
			expect(screen.getByTestId("tabs-more")).toHaveAttribute("aria-hidden", "true");

			layout(202);
			act(() => {
				fireEvent.scroll(screen.getByRole("group", { name: "Family" }));
			});
			expect(screen.queryByTestId("tabs-more")).not.toBeInTheDocument();
		});

		it("shows no fade when every tab fits", () => {
			renderTabs("load");

			expect(screen.queryByTestId("tabs-more")).not.toBeInTheDocument();
		});
	});
});
