import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { SaveBar } from "./SaveBar";

describe("SaveBar", () => {
	it("is a named region with Discard and a Save button tied to the form", async () => {
		const onDiscard = vi.fn();
		render(<SaveBar saving={false} error={null} formId="settings-form" onDiscard={onDiscard} />);

		expect(screen.getByRole("region", { name: "Unsaved changes" })).toHaveTextContent("Unsaved changes");
		expect(screen.getByRole("button", { name: "Save" })).toHaveAttribute("type", "submit");
		expect(screen.getByRole("button", { name: "Save" })).toHaveAttribute("form", "settings-form");
		await userEvent.click(screen.getByRole("button", { name: "Discard" }));
		expect(onDiscard).toHaveBeenCalledOnce();
	});

	it("disables both buttons while saving and shows the error", () => {
		render(<SaveBar saving error="Save failed: boom" formId="f" onDiscard={vi.fn()} />);

		expect(screen.getByRole("button", { name: "Saving…" })).toBeDisabled();
		expect(screen.getByRole("button", { name: "Discard" })).toBeDisabled();
		expect(screen.getByRole("alert")).toHaveTextContent("Save failed: boom");
	});
});
