import type { ReactElement } from "react";
import { useNavigate } from "react-router";
import { renderWithProviders } from "./renderWithProviders";

/** The shared providers plus a navigate button, so one mounted instance can change its URL range to `shiftUrl`. */
export function renderWithNavigate(ui: ReactElement, url: string, shiftUrl: string) {
	function Controls() {
		const navigate = useNavigate();
		return (
			<button type="button" onClick={() => navigate(shiftUrl)}>
				Shift past the selection
			</button>
		);
	}

	return renderWithProviders(
		<>
			<Controls />
			{ui}
		</>,
		url,
	);
}
