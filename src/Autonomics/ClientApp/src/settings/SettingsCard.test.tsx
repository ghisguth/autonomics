import { render, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { SettingsCard } from "./SettingsCard";

describe("SettingsCard", () => {
	it("names the fieldset group by its legend and puts the h2 inside it", () => {
		render(
			<SettingsCard as="fieldset" title="Readiness Throttle" description="About it">
				<input aria-label="Inner" />
			</SettingsCard>,
		);

		const group = screen.getByRole("group", { name: "Readiness Throttle" });
		expect(within(group).getByRole("heading", { level: 2, name: "Readiness Throttle" })).toBeInTheDocument();
		expect(group.querySelector("legend")).toContainElement(screen.getByRole("heading", { level: 2 }));
		expect(within(group).getByText("About it")).toBeInTheDocument();
		expect(within(group).getByLabelText("Inner")).toBeInTheDocument();
	});

	it("names the section region by its h2", () => {
		render(
			<SettingsCard as="section" title="Apply to activities">
				<p>Body</p>
			</SettingsCard>,
		);

		const region = screen.getByRole("region", { name: "Apply to activities" });
		expect(within(region).getByRole("heading", { level: 2 })).toHaveTextContent("Apply to activities");
		expect(within(region).getByText("Body")).toBeInTheDocument();
	});
});
