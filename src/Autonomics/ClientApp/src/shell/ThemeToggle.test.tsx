import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { ThemeToggle } from "./ThemeToggle";
import { THEME_KEY } from "./theme";

describe("ThemeToggle", () => {
	it("switches to dark, adds .dark to <html> and remembers it", async () => {
		render(<ThemeToggle />);

		await userEvent.click(screen.getByRole("button", { name: "Switch to dark theme" }));

		expect(document.documentElement).toHaveClass("dark");
		expect(localStorage.getItem(THEME_KEY)).toBe("dark");
		expect(screen.getByRole("button", { name: "Switch to light theme" })).toBeInTheDocument();
	});

	it("switches back to light", async () => {
		document.documentElement.classList.add("dark");
		render(<ThemeToggle />);

		await userEvent.click(screen.getByRole("button", { name: "Switch to light theme" }));

		expect(document.documentElement).not.toHaveClass("dark");
		expect(localStorage.getItem(THEME_KEY)).toBe("light");
	});
});
