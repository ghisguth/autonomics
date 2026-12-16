import type { ReactElement } from "react";
import { useNavigate } from "react-router";
import { renderWithProviders } from "./renderWithProviders";

/** The shared providers plus two navigate buttons, so one mounted instance can change its URL range. */
export function renderWithNavigate(ui: ReactElement, url = "/") {
	function Controls() {
		const navigate = useNavigate();
		return (
			<>
				<button type="button" onClick={() => navigate("/?from=2026-10-01&to=2026-10-16")}>
					Widen to October
				</button>
				<button type="button" onClick={() => navigate("/?from=2026-10-16&to=2026-12-09")}>
					Shift past the selection
				</button>
			</>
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
