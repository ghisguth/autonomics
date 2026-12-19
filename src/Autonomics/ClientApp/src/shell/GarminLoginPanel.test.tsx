import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import { GarminLoginPanel, type GarminLoginPanelProps } from "./GarminLoginPanel";

function renderPanel(overrides: Partial<GarminLoginPanelProps> = {}) {
	const props: GarminLoginPanelProps = { step: "password", pending: false, error: null, secondsLeft: null, onSubmitPassword: vi.fn(), onSubmitCode: vi.fn(), onClose: vi.fn(), ...overrides };
	render(<GarminLoginPanel {...props} />);
	return props;
}

describe("GarminLoginPanel", () => {
	it("asks for the password with the browser's password-manager hints and hands it over once", async () => {
		const props = renderPanel();

		const input = screen.getByLabelText("Password");
		expect(input).toHaveAttribute("type", "password");
		expect(input).toHaveAttribute("autocomplete", "current-password");
		await userEvent.setup().type(input, "mock-password");
		await userEvent.setup().click(screen.getByRole("button", { name: "Log in" }));

		expect(props.onSubmitPassword).toHaveBeenCalledExactlyOnceWith("mock-password");
		expect(input).toHaveValue("");
	});

	it("asks for the MFA code with a one-time-code hint and shows the countdown as m:ss", async () => {
		const props = renderPanel({ step: "mfa", secondsLeft: 272 });

		const input = screen.getByLabelText("MFA code");
		expect(input).toHaveAttribute("autocomplete", "one-time-code");
		expect(input).toHaveAttribute("inputmode", "numeric");
		expect(screen.getByText("Code expires in 4:32")).toBeInTheDocument();
		await userEvent.setup().type(input, "123456");
		await userEvent.setup().click(screen.getByRole("button", { name: "Verify" }));

		expect(props.onSubmitCode).toHaveBeenCalledExactlyOnceWith("123456");
		expect(input).toHaveValue("");
	});

	it("pads the seconds of the countdown", () => {
		renderPanel({ step: "mfa", secondsLeft: 65 });

		expect(screen.getByText("Code expires in 1:05")).toBeInTheDocument();
	});

	it("disables the submit button while a request is pending", () => {
		renderPanel({ pending: true });

		expect(screen.getByRole("button", { name: "Logging in…" })).toBeDisabled();
	});

	it("shows an error as an alert", () => {
		renderPanel({ error: "Garmin rejected the password." });

		expect(screen.getByRole("alert")).toHaveTextContent("Garmin rejected the password.");
	});

	it("confirms the connection and closes", async () => {
		const props = renderPanel({ step: "connected" });

		expect(screen.getByText("Connected to Garmin.")).toBeInTheDocument();
		expect(screen.queryByText(/catch-up/)).not.toBeInTheDocument();
		expect(screen.queryByLabelText("Password")).not.toBeInTheDocument();
		await userEvent.setup().click(screen.getByRole("button", { name: "Close" }));
		expect(props.onClose).toHaveBeenCalledTimes(1);
	});

	it("disables both password and MFA submit buttons with the offline title when offline", () => {
		const { rerender } = render(<GarminLoginPanel step="password" pending={false} offline error={null} secondsLeft={null} onSubmitPassword={vi.fn()} onSubmitCode={vi.fn()} onClose={vi.fn()} />);

		const loginButton = screen.getByRole("button", { name: "Log in" });
		expect(loginButton).toBeDisabled();
		expect(loginButton).toHaveAttribute("title", OFFLINE_TITLE);

		rerender(<GarminLoginPanel step="mfa" pending={false} offline error={null} secondsLeft={60} onSubmitPassword={vi.fn()} onSubmitCode={vi.fn()} onClose={vi.fn()} />);

		const verifyButton = screen.getByRole("button", { name: "Verify" });
		expect(verifyButton).toBeDisabled();
		expect(verifyButton).toHaveAttribute("title", OFFLINE_TITLE);
	});
});
