import { useQuery } from "@tanstack/react-query";
import { act, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import { renderWithProviders } from "../test/renderWithProviders";
import { reportServerReachable, reportServerUnreachable } from "../offline/useOnlineStatus";
import { OfflineBanner } from "./OfflineBanner";

function Observer({ queryKey }: { queryKey: readonly string[] }) {
	useQuery({ queryKey, queryFn: async () => "ok", enabled: false });
	return null;
}

describe("OfflineBanner", () => {
	afterEach(() => {
		reportServerReachable();
		vi.restoreAllMocks();
	});

	it("hides while the server is reachable", () => {
		renderWithProviders(<OfflineBanner />);

		expect(screen.queryByRole("status")).not.toBeInTheDocument();
		expect(screen.queryByText(/Offline/)).not.toBeInTheDocument();
	});

	it("shows the oldest fetch time among currently observed successful queries while offline", () => {
		const client = createQueryClient(false);
		const older = new Date("2026-12-18T14:30:00Z").getTime();
		const newer = new Date("2026-12-18T15:45:00Z").getTime();
		const unobserved = new Date("2026-12-18T10:00:00Z").getTime();
		client.setQueryData(["observed-old"], "a", { updatedAt: older });
		client.setQueryData(["observed-new"], "b", { updatedAt: newer });
		client.setQueryData(["unobserved"], "c", { updatedAt: unobserved });

		renderWithProviders(
			<>
				<Observer queryKey={["observed-old"]} />
				<Observer queryKey={["observed-new"]} />
				<OfflineBanner />
			</>,
			"/",
			client,
		);

		act(() => {
			reportServerUnreachable();
		});

		const banner = screen.getByRole("region", { name: "Offline mode" });
		expect(banner).toHaveClass("bg-caution-subtle", "border-hairline");
		expect(banner).toHaveTextContent("Offline · data from 2026-12-18 06:30 PST");
		expect(banner.querySelector("svg")).toHaveClass("text-caution");
		expect(banner).not.toHaveTextContent("02:00");
		expect(banner.innerHTML).not.toContain("text-brand");
	});

	it("shows a fallback message when no observed query has cached data yet", () => {
		renderWithProviders(<OfflineBanner />);

		act(() => {
			reportServerUnreachable();
		});

		expect(screen.getByRole("region", { name: "Offline mode" })).toHaveTextContent("Offline · no cached data yet");
	});
});
