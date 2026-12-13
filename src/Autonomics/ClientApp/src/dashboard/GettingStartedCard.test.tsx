import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { GettingStartedCardView } from "./GettingStartedCard";

const upload = <button type="button">Upload FitIndex CSV</button>;

describe("GettingStartedCardView", () => {
	it("points to the banner while Garmin is not connected", () => {
		render(<GettingStartedCardView garmin="disconnected" upload={upload} />);

		expect(screen.getByRole("heading", { name: "Getting started" })).toBeInTheDocument();
		expect(screen.getByText("Connect Garmin from the banner above.")).toBeInTheDocument();
		expect(screen.getByText(/loads the last 60 days/)).toBeInTheDocument();
		const items = screen.getAllByRole("listitem");
		expect(items).toHaveLength(3);
		expect(items[2]).toContainElement(screen.getByRole("button", { name: "Upload FitIndex CSV" }));
	});

	it("says Garmin is connected once it is", () => {
		render(<GettingStartedCardView garmin="connected" upload={upload} />);

		expect(screen.getByText("Garmin is connected.")).toBeInTheDocument();
		expect(screen.queryByText("Connect Garmin from the banner above.")).not.toBeInTheDocument();
	});

	it("names the README when no Garmin e-mail is set", () => {
		render(<GettingStartedCardView garmin="notConfigured" upload={upload} />);

		expect(screen.getByText("Set your Garmin e-mail (see the README), then connect from the banner above.")).toBeInTheDocument();
		expect(screen.queryByText("Connect Garmin from the banner above.")).not.toBeInTheDocument();
	});
});
