import { screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { StatusResponse } from "../api/types";
import { renderWithProviders } from "../test/renderWithProviders";
import { ServiceInfo } from "./ServiceInfo";
import { answerByPath, json } from "./testFixtures";

const sha = "8f3c2a1b9d4e7f60a5c1e2b3d4f5a6b7c8d9e0f1";

function status(commit: string | null): StatusResponse {
	return {
		application: "Autonomics",
		version: commit ? `1.0.0+${commit}` : "1.0.0",
		commit,
		environment: "Development",
		serverTimeUtc: "2026-12-08T12:00:00Z",
		database: "reachable",
		blobDatabase: "reachable",
		timeZone: "America/Los_Angeles",
		today: "2026-12-08",
		nextScheduledSyncAt: "2026-11-18T23:00:00.000Z",
	};
}

describe("ServiceInfo", () => {
	afterEach(() => vi.restoreAllMocks());

	it("shows the first 12 characters of the build commit, the whole sha in its title", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(answerByPath({ status: () => json(status(sha)) }));

		renderWithProviders(<ServiceInfo />);

		const commit = await screen.findByText(sha.slice(0, 12));
		expect(commit).toHaveAttribute("title", sha);
		expect(commit).toHaveClass("text-secondary", "break-all");
		expect(screen.getByText("Commit").nextElementSibling).toBe(commit);
	});

	it("shows unknown, muted, for a build without a commit", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(answerByPath({ status: () => json(status(null)) }));

		renderWithProviders(<ServiceInfo />);

		expect(await screen.findByText("unknown")).toHaveClass("text-muted");
	});
});
