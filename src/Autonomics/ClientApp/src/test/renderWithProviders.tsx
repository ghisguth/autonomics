import { QueryClientProvider } from "@tanstack/react-query";
import { render, type RenderResult } from "@testing-library/react";
import type { ReactElement } from "react";
import { MemoryRouter } from "react-router";
import { createQueryClient } from "../api/queries";

/** Renders under a fresh query client (no retries) and a router at `url` (a path under the app's base path). */
export function renderWithProviders(ui: ReactElement, url = "/"): RenderResult {
	const client = createQueryClient(false);
	return render(
		<QueryClientProvider client={client}>
			<MemoryRouter initialEntries={[url]}>{ui}</MemoryRouter>
		</QueryClientProvider>,
	);
}
