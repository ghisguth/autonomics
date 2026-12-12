import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { BodyMeasurementDto } from "../api/types";
import { TapeChange } from "./TapeChange";
import { emptyReading } from "./testFixtures";

const tapeAt = (measuredLocal: string, values: Partial<BodyMeasurementDto>) => ({ ...emptyReading("tape", measuredLocal), ...values });

/** The cell texts of a site's row, the site name first. */
function row(site: string): (string | null)[] {
	const tr = within(screen.getByRole("table", { name: "Tape change" }))
		.getByRole("rowheader", { name: site })
		.closest("tr")!;
	return [...within(tr).getAllByRole("rowheader"), ...within(tr).getAllByRole("cell")].map((cell) => cell.textContent);
}

describe("TapeChange", () => {
	it("shows first, last and change of a site measured on both readings, with no extra date", () => {
		render(<TapeChange readings={[tapeAt("2026-11-10 08:00:00", { waistCm: 84.5 }), tapeAt("2026-11-12 08:00:00", { waistCm: 84 })]} />);

		expect(row("Waist")).toEqual(["Waist", "84.5", "84.0", "-0.5"]);
	});

	it("shows a dash under First and the value with its own date under Last for a site only on the first reading", () => {
		render(<TapeChange readings={[tapeAt("2026-11-10 08:00:00", { waistCm: 84.5, neckCm: 38 }), tapeAt("2026-11-12 08:00:00", { waistCm: 84 })]} />);

		expect(row("Neck")).toEqual(["Neck", "—", "38.0Nov 10", "—"]);
	});

	it("shows no extra date for a site only on the last reading", () => {
		render(<TapeChange readings={[tapeAt("2026-11-10 08:00:00", { waistCm: 84.5 }), tapeAt("2026-11-12 08:00:00", { waistCm: 84, neckCm: 38 })]} />);

		expect(row("Neck")).toEqual(["Neck", "—", "38.0", "—"]);
	});

	it("puts each side's own date after that side's value on a limb measured on different readings", () => {
		render(<TapeChange readings={[tapeAt("2026-11-10 08:00:00", { waistCm: 84.5, bicepsLeftCm: 38 }), tapeAt("2026-11-12 08:00:00", { waistCm: 84, bicepsRightCm: 37 })]} />);

		expect(row("Biceps")).toEqual(["Biceps", "—", "38.0Nov 10 / 37.0", "—"]);
	});
});
