import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { createQueryClient } from "../api/queries";
import type { FitIndexUploadResponse } from "../api/types";
import { OFFLINE_TITLE, reportServerReachable, reportServerUnreachable } from "../offline/useOnlineStatus";
import { renderWithProviders } from "../test/renderWithProviders";
import { FitIndexUpload } from "./FitIndexUpload";

const stored: FitIndexUploadResponse = { uploadId: 4, kind: "scale", filename: "fitindex-export.csv", sha256: "abc", alreadyStored: false, readings: 12, bodyMeasurementRows: 12 };

function csv() {
	return new File(["Time,Weight"], "private-scale-export.csv", { type: "text/csv" });
}

describe("FitIndexUpload", () => {
	afterEach(() => {
		reportServerReachable();
		vi.restoreAllMocks();
	});

	it("offers a hidden CSV input behind the upload button", () => {
		renderWithProviders(<FitIndexUpload />);

		expect(screen.getByRole("button", { name: "Upload FitIndex CSV" })).toHaveClass("h-11", "w-11");
		expect(screen.getByLabelText("FitIndex CSV file", { selector: "input" })).toHaveAttribute("accept", ".csv,text/csv");
		expect(screen.getByRole("status")).toBeEmptyDOMElement();
	});

	// Class only: jsdom has no layout; the browser evidence of M1.37 is the proof.
	it("gives a message its own line below sm while the region stays mounted", () => {
		renderWithProviders(<FitIndexUpload />);

		const status = screen.getByRole("status");
		expect(status).toHaveClass("max-sm:order-last", "max-sm:basis-full");
		expect(status).toHaveClass("sm:max-w-56", "sm:truncate");
		expect(status).not.toHaveClass("max-w-56");
		expect(status).not.toHaveClass("truncate");
		expect(status.parentElement).toHaveClass("max-sm:contents");
	});

	it("opens the file picker from the button", async () => {
		renderWithProviders(<FitIndexUpload />);
		const click = vi.spyOn(HTMLInputElement.prototype, "click").mockImplementation(() => undefined);

		await userEvent.click(screen.getByRole("button", { name: "Upload FitIndex CSV" }));

		expect(click).toHaveBeenCalledTimes(1);
	});

	it("reports the stored upload without the local file name and refreshes body data", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify(stored)));
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		renderWithProviders(<FitIndexUpload />, "/", client);

		await userEvent.upload(screen.getByLabelText("FitIndex CSV file"), csv());

		expect(await screen.findByText("Uploaded scale CSV: 12 readings")).toBeInTheDocument();
		expect(screen.getByRole("status")).not.toHaveTextContent("private-scale-export");
		expect(fetchMock.mock.calls[0][0]).toBe("/autonomics/api/fitindex/uploads");
		expect(invalidate.mock.calls.map(([filters]) => filters?.queryKey)).toEqual([["body"], ["weekly"], ["summary"], ["hypotheses"]]);
	});

	it("says when the upload was already stored", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({ ...stored, kind: "tape", readings: 3, alreadyStored: true })));
		renderWithProviders(<FitIndexUpload />);

		await userEvent.upload(screen.getByLabelText("FitIndex CSV file"), csv());

		expect(await screen.findByText("Uploaded tape CSV: 3 readings, already stored")).toBeInTheDocument();
	});

	it("shows the problem detail when the upload is refused", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({ title: "Invalid CSV", detail: "Line 3: unreadable date" }), { status: 400 }));
		const client = createQueryClient(false);
		const invalidate = vi.spyOn(client, "invalidateQueries");
		renderWithProviders(<FitIndexUpload />, "/", client);

		await userEvent.upload(screen.getByLabelText("FitIndex CSV file"), csv());

		expect(await screen.findByText("Upload failed: Line 3: unreadable date")).toBeInTheDocument();
		expect(invalidate).not.toHaveBeenCalled();
	});

	it("falls back to the title, then to the HTTP status", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch");
		fetchMock.mockImplementationOnce(async () => new Response(JSON.stringify({ title: "Unsupported file" }), { status: 400 }));
		fetchMock.mockImplementationOnce(async () => new Response("", { status: 502 }));
		renderWithProviders(<FitIndexUpload />);
		const input = screen.getByLabelText("FitIndex CSV file");

		await userEvent.upload(input, csv());
		expect(await screen.findByText("Upload failed: Unsupported file")).toBeInTheDocument();

		await userEvent.upload(input, csv());
		expect(await screen.findByText("Upload failed: HTTP 502")).toBeInTheDocument();
	});

	it("is disabled with the offline title when the server cannot be reached", () => {
		reportServerUnreachable();
		renderWithProviders(<FitIndexUpload />);

		const button = screen.getByRole("button", { name: "Upload FitIndex CSV" });
		expect(button).toBeDisabled();
		expect(button).toHaveAttribute("title", OFFLINE_TITLE);
	});
});
