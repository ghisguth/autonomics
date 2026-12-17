import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { HypothesesView } from "./HypothesesView";
import { hypotheses } from "./testFixtures";

const notEnough = "Not enough data for this test";

function renderView(props: { h4Open?: boolean; onToggleH4?: () => void } = {}) {
	return render(<HypothesesView data={hypotheses} h4Open={props.h4Open ?? false} onToggleH4={props.onToggleH4 ?? vi.fn()} />);
}

/** The main table; every row assertion reads its cells here, the card list only carries the block class. */
function mainTable() {
	return screen.getByRole("table", { name: "Hypothesis tests" });
}

/** One row of the main table, found by its key in the first cell. */
function rowOf(key: string): HTMLElement {
	const rows = within(mainTable()).getAllByRole("row").slice(1);
	const row = rows.find((candidate) => within(candidate).getAllByRole("cell")[0]?.textContent?.startsWith(`${key} `));
	expect(row, `a row for ${key}`).toBeDefined();
	return row!;
}

describe("HypothesesView", () => {
	it("prints the header line with weeks, the week range, the evaluable count and the family size", () => {
		renderView();

		expect(screen.getByText("52 weeks · Nov 24, 2025 – Nov 16, 2026 · 12 of 14 tests evaluable · BH q = 0.05")).toBeInTheDocument();
	});

	it("shows one row per test in the API's order", () => {
		renderView();

		const rows = within(mainTable()).getAllByRole("row");
		expect(rows).toHaveLength(hypotheses.tests.length + 1);
		rows.slice(1).forEach((row, index) => {
			expect(within(row).getAllByRole("cell")[0]?.textContent?.startsWith(`${hypotheses.tests[index].key} `)).toBe(true);
		});
	});

	// passes-at-base: the zebra threshold stays "more than ten tests" (M6.59 names it ZEBRA_ABOVE_ROWS, value unchanged)
	it("zebra-stripes only a table of more than ten tests", () => {
		const many = (n: number) => Array.from({ length: n }, (_, i) => ({ ...hypotheses.tests[i % hypotheses.tests.length], key: `T${i}` }));
		const striped = () =>
			within(mainTable())
				.getAllByRole("row")
				.slice(1)
				.some((row) => row.className.includes("bg-surface-muted"));
		const { rerender } = render(<HypothesesView data={{ ...hypotheses, tests: many(10) }} h4Open={false} onToggleH4={vi.fn()} />);
		expect(striped()).toBe(false);

		rerender(<HypothesesView data={{ ...hypotheses, tests: many(11) }} h4Open={false} onToggleH4={vi.fn()} />);
		expect(striped()).toBe(true);
	});

	it("stripes the zebra by the test index, not the DOM row, so opening the H4 scan never flips the stripes", () => {
		renderView({ h4Open: true });

		// Read the main table's direct rows only: the scan row and the nested scan table are not test rows.
		const rows = Array.from(mainTable().querySelector("tbody")!.rows);
		hypotheses.tests.forEach((test, index) => {
			const row = rows.find((candidate) => candidate.querySelector("td")?.textContent?.startsWith(`${test.key} `));
			expect(row, `a row for ${test.key}`).toBeDefined();
			expect(row!.classList.contains("bg-surface-muted"), test.key).toBe(index % 2 === 1);
		});
	});

	it("marks the row whose sign is opposite of expected, and only that one", () => {
		renderView();

		expect(within(rowOf("H3")).getByText("Opposite of expected")).toBeInTheDocument();
		expect(within(rowOf("H1")).queryByText("Opposite of expected")).toBeNull();
	});

	it("prints the p columns like the POC and a null p as — with its reason", () => {
		renderView();

		const cellsOf = (key: string) =>
			within(mainTable())
				.getAllByRole("row")
				.slice(1)
				.find((row) => within(row).getAllByRole("cell")[0]?.textContent?.startsWith(`${key} `))!;
		const cells = (key: string) => within(cellsOf(key)).getAllByRole("cell");

		// p 5e-7 and its BH adjustment both read <0.0001; the no-effect row separates the two columns.
		expect(cells("H1")[5]).toHaveTextContent("<0.0001");
		expect(cells("H1")[6]).toHaveTextContent("<0.0001");
		expect(cells("H2b")[5]).toHaveTextContent("0.6766");
		expect(cells("H2b")[6]).toHaveTextContent("0.7900");

		const nullP = cells("H5")[5];
		expect(nullP).toHaveTextContent("—");
		expect(within(nullP).getByText("—")).toHaveAttribute("title", notEnough);
		expect(cells("H5")[6]).toHaveTextContent("—");
	});

	it("labels every verdict through the chip, all five wording M4.3 named", () => {
		renderView();

		for (const label of ["Holds", "Suggestive", "Weak", "No effect", "Not enough data"]) {
			expect(within(mainTable()).getAllByText(label).length, label).toBeGreaterThan(0);
		}
	});

	it("keeps the H4 lag scan collapsed until the prop opens it, and marks the best lag", async () => {
		const onToggleH4 = vi.fn();
		const collapsed = renderView({ onToggleH4 });
		expect(screen.queryByRole("table", { name: "H4 lag scan" })).toBeNull();

		// The toggle sits in both the table row and the card; the click test reads the row's.
		await userEvent.click(within(rowOf("H4")).getByRole("button", { name: "Show the H4 lag scan" }));
		expect(onToggleH4).toHaveBeenCalledOnce();
		collapsed.unmount();

		renderView({ h4Open: true });
		// The open scan panel sits inside the table block, right under the H4 row; the card list carries its own copy.
		const block = mainTable().closest("div.sm\\:block") as HTMLElement;
		const scan = within(within(block).getByRole("table", { name: "H4 lag scan" }));
		const rows = scan.getAllByRole("row");
		expect(rows).toHaveLength(11);
		const best = rows.slice(1).find((row) => within(row).queryByText("best") !== null);
		expect(best).toBeDefined();
		expect(within(best!).getAllByRole("cell")[0]).toHaveTextContent("4");
	});

	it("splits responsive by classes: the table block at sm and up, the card list below", () => {
		renderView({ h4Open: true });

		const tableBlock = mainTable().closest("div.sm\\:block");
		expect(tableBlock).not.toBeNull();
		expect(tableBlock).toHaveClass("hidden");
		expect(tableBlock).toHaveClass("sm:block");

		const list = screen.getByRole("list");
		expect(list).toHaveClass("sm:hidden");
		// The open scan panel is one extra list item, right after the H4 card.
		expect(within(list).getAllByRole("listitem")).toHaveLength(hypotheses.tests.length + 1);
	});

	it("opens the scan as a row right after the H4 row, and the toggle names it with aria-controls", () => {
		renderView({ h4Open: true });

		const row = rowOf("H4");
		const panel = row.nextElementSibling as HTMLElement | null;
		expect(panel).not.toBeNull();
		expect(panel!.id).toBe("h4-lag-scan");
		expect(within(panel!).getByRole("table", { name: "H4 lag scan" })).toBeInTheDocument();
		expect(within(row).getByRole("button", { name: "Hide the H4 lag scan" })).toHaveAttribute("aria-controls", "h4-lag-scan");
	});

	it("opens the scan as a card right after the H4 card in the small-screen list", () => {
		renderView({ h4Open: true });

		const cards = within(screen.getByRole("list")).getAllByRole("listitem");
		const h4Card = cards.find((card) => card.textContent?.startsWith("H4") === true);
		expect(h4Card, "the H4 card").toBeDefined();
		const panel = h4Card!.nextElementSibling as HTMLElement | null;
		expect(panel).not.toBeNull();
		expect(panel!.id).toBe("h4-lag-scan-cards");
		expect(within(panel!).getByRole("table", { name: "H4 lag scan" })).toBeInTheDocument();
		expect(within(h4Card!).getByRole("button", { name: "Hide the H4 lag scan" })).toHaveAttribute("aria-controls", "h4-lag-scan-cards");
	});

	it("styles the toggle as an action link with a 44 px target and no brand text", () => {
		renderView();

		const toggle = within(rowOf("H4")).getByRole("button", { name: "Show the H4 lag scan" });
		for (const cls of ["text-muted", "hover:text-primary", "hover:underline", "underline-offset-4", "min-h-11", "text-xs", "focus-visible:outline-2", "focus-visible:outline-brand"]) {
			expect(toggle, cls).toHaveClass(cls);
		}
		for (const cls of ["text-brand", "decoration-hairline-strong", "h-11", "sm:h-8"]) {
			expect(toggle, cls).not.toHaveClass(cls);
		}
	});
});
