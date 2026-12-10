import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { useLocation } from "react-router";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderWithProviders } from "../test/renderWithProviders";
import { BodyPage } from "./BodyPage";
import { readings } from "./testFixtures";

const range = "from=2026-11-10&to=2026-11-12";

function Probe() {
	return <output aria-label="location">{useLocation().search}</output>;
}

function page(url: string) {
	return renderWithProviders(
		<>
			<BodyPage />
			<Probe />
		</>,
		url,
	);
}

describe("BodyPage", () => {
	beforeEach(() => {
		vi.stubGlobal("ResizeObserver", undefined);
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify(readings)));
	});
	afterEach(() => vi.restoreAllMocks());

	it("fetches once for both tabs and sets family on a tab click, keeping the range", async () => {
		page(`/body?${range}`);
		await userEvent.setup().click(await screen.findByRole("button", { name: "Tape" }));

		expect(await screen.findByRole("heading", { level: 3, name: "Torso" })).toBeInTheDocument();
		expect(screen.getByLabelText("location")).toHaveTextContent(`${range}&family=tape`);
		expect(vi.mocked(fetch).mock.calls.map((call) => String(call[0]))).toEqual([`/autonomics/api/body?${range}`]);
	});

	// passes-at-base: pins the existing fallback to the first family
	it("shows the scale family for an unknown family", async () => {
		page(`/body?${range}&family=nope`);

		expect(await screen.findByRole("button", { name: "Scale" })).toHaveAttribute("aria-pressed", "true");
	});

	it("shows the problem title when the API answers 400", async () => {
		vi.mocked(fetch).mockImplementation(async () => new Response(JSON.stringify({ title: "Range too long.", status: 400 }), { status: 400 }));

		page(`/body?${range}`);

		expect(await screen.findByRole("alert")).toHaveTextContent("Body measurements unavailable: Range too long.");
	});
});
