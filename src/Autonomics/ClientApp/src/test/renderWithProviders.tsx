import { QueryClientProvider, type QueryClient } from "@tanstack/react-query";
import { render, type RenderResult } from "@testing-library/react";
import type { ReactElement } from "react";
import { MemoryRouter } from "react-router";
import { createQueryClient } from "../api/queries";

/** Renders under a fresh query client (no retries, or the given one) and a router at `url` (a path below the base path). */
export function renderWithProviders(ui: ReactElement, url = "/", client: QueryClient = createQueryClient(false)): RenderResult {
	return render(
		<QueryClientProvider client={client}>
			<MemoryRouter initialEntries={[url]}>{ui}</MemoryRouter>
		</QueryClientProvider>,
	);
}
