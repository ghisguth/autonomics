import { act, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { OFFLINE_TITLE, reportServerReachable, reportServerUnreachable } from "../offline/useOnlineStatus";
import { renderWithProviders } from "../test/renderWithProviders";
import { ExportMenu } from "./ExportMenu";

const url = "/?from=2026-09-12&to=2026-12-10";
const report = "# Health & Fitness Progress Report\n\nbody\n";
const downloadUrl = "/autonomics/api/export/markdown?from=2026-09-12&to=2026-12-10";

function answerReport() {
	return vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(report, { headers: { "Content-Type": "text/markdown; charset=utf-8" } }));
}

/** jsdom's Blob has no `text()`. */
function readBlob(blob: Blob): Promise<string> {
	return new Promise((resolve, reject) => {
		const reader = new FileReader();
		reader.onload = () => resolve(String(reader.result));
		reader.onerror = () => reject(reader.error);
		reader.readAsText(blob);
	});
}

async function openMenu(options?: Parameters<typeof userEvent.setup>[0]) {
	const user = userEvent.setup(options);
	await user.click(screen.getByRole("button", { name: "Export as Markdown" }));
	return user;
}

/** Call after `userEvent.setup()` (inside `openMenu`), which installs its own clipboard. */
function stubClipboard(clipboard: { writeText: ReturnType<typeof vi.fn>; write?: ReturnType<typeof vi.fn> }) {
	Object.defineProperty(navigator, "clipboard", { value: clipboard, configurable: true });
}

/** Plain HTTP on a LAN address: no Clipboard API, not a secure context. Call after `openMenu()`. */
function removeClipboard() {
	Object.defineProperty(navigator, "clipboard", { value: undefined, configurable: true });
	Object.defineProperty(window, "isSecureContext", { value: false, configurable: true });
}

describe("ExportMenu", () => {
	const originalClipboard = Object.getOwnPropertyDescriptor(navigator, "clipboard");
	const originalCreate = Object.getOwnPropertyDescriptor(URL, "createObjectURL");
	const originalRevoke = Object.getOwnPropertyDescriptor(URL, "revokeObjectURL");
	const originalSecureContext = Object.getOwnPropertyDescriptor(window, "isSecureContext");
	const originalExecCommand = Object.getOwnPropertyDescriptor(document, "execCommand");

	beforeEach(() => {
		Object.defineProperty(URL, "createObjectURL", { value: vi.fn(() => "blob:report"), configurable: true, writable: true });
		Object.defineProperty(URL, "revokeObjectURL", { value: vi.fn(), configurable: true, writable: true });
	});

	afterEach(() => {
		vi.restoreAllMocks();
		vi.unstubAllGlobals();
		for (const [name, original, target] of [
			["clipboard", originalClipboard, navigator],
			["createObjectURL", originalCreate, URL],
			["revokeObjectURL", originalRevoke, URL],
			["isSecureContext", originalSecureContext, window],
			["execCommand", originalExecCommand, document],
		] as const) {
			if (original) {
				Object.defineProperty(target, name, original);
			} else {
				Reflect.deleteProperty(target, name);
			}
		}
	});

	it("offers an icon trigger with a 44 px touch target and a status region", () => {
		renderWithProviders(<ExportMenu />, url);

		expect(screen.getByRole("button", { name: "Export as Markdown" })).toHaveClass("h-11", "w-11");
		expect(screen.getByRole("status")).toBeEmptyDOMElement();
	});

	it("opens a menu with the two actions", async () => {
		renderWithProviders(<ExportMenu />, url);

		await openMenu();

		expect(screen.getByRole("menuitem", { name: "Download Markdown" })).toBeInTheDocument();
		expect(screen.getByRole("menuitem", { name: "Copy as Markdown" })).toBeInTheDocument();
	});

	it("downloads the range as a file named after it", async () => {
		const fetchMock = answerReport();
		const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
			expect(this.download).toBe("autonomics-2026-09-12-2026-12-10.md");
			expect(this.href).toBe("blob:report");
		});
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		await user.click(screen.getByRole("menuitem", { name: "Download Markdown" }));

		expect(await screen.findByText("Downloaded autonomics-2026-09-12-2026-12-10.md")).toBeInTheDocument();
		expect(fetchMock.mock.calls[0][0]).toBe(downloadUrl);
		expect(click).toHaveBeenCalledTimes(1);
	});

	it("revokes the object URL after the click, not in the same tick", async () => {
		vi.useFakeTimers({ shouldAdvanceTime: true });
		answerReport();
		const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu({ advanceTimers: vi.advanceTimersByTime });
		await user.click(screen.getByRole("menuitem", { name: "Download Markdown" }));

		expect(await screen.findByText("Downloaded autonomics-2026-09-12-2026-12-10.md")).toBeInTheDocument();
		expect(click).toHaveBeenCalledTimes(1);
		expect(URL.revokeObjectURL).not.toHaveBeenCalled();
		await vi.advanceTimersByTimeAsync(1000);
		expect(URL.revokeObjectURL).toHaveBeenCalledWith("blob:report");
		expect(vi.mocked(URL.revokeObjectURL).mock.invocationCallOrder[0]).toBeGreaterThan(click.mock.invocationCallOrder[0]);
		vi.useRealTimers();
	});

	it("disables the trigger while an export is in flight, so a second tap starts no second fetch", async () => {
		const fetchMock = vi.spyOn(globalThis, "fetch").mockImplementation(() => new Promise<Response>(() => undefined));
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		await user.click(screen.getByRole("menuitem", { name: "Download Markdown" }));
		const trigger = screen.getByRole("button", { name: "Export as Markdown" });
		await user.click(trigger);
		for (const item of screen.queryAllByRole("menuitem")) {
			expect(item).toHaveAttribute("aria-disabled", "true");
			await user.click(item);
		}

		expect(trigger).toBeDisabled();
		expect(fetchMock).toHaveBeenCalledTimes(1);
	});

	it("shows a failure below sm on its own full-width line instead of hiding it", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }));
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		await user.click(screen.getByRole("menuitem", { name: "Download Markdown" }));

		const status = await screen.findByText("Export failed: No database is configured.");
		expect(status).toHaveAttribute("role", "status");
		expect(status).toHaveClass("max-sm:order-last", "max-sm:basis-full", "text-bad");
		expect(status).not.toHaveClass("max-sm:sr-only");
		expect(status.parentElement).toHaveClass("max-sm:contents");
	});

	it("copies the body with writeText when there is no ClipboardItem", async () => {
		answerReport();
		const writeText = vi.fn(async () => undefined);
		vi.stubGlobal("ClipboardItem", undefined);
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		stubClipboard({ writeText });
		await user.click(screen.getByRole("menuitem", { name: "Copy as Markdown" }));

		expect(await screen.findByText("Copied as Markdown")).toBeInTheDocument();
		expect(writeText).toHaveBeenCalledWith(report);
	});

	it("copies through a ClipboardItem written in the click, before the fetch has answered", async () => {
		let answer: (response: Response) => void = () => undefined;
		vi.spyOn(globalThis, "fetch").mockImplementation(() => new Promise<Response>((resolve) => (answer = resolve)));
		const items: Array<Record<string, Promise<Blob>>> = [];
		class FakeClipboardItem {
			constructor(data: Record<string, Promise<Blob>>) {
				items.push(data);
			}
		}
		const write = vi.fn(async (list: FakeClipboardItem[]) => {
			expect(list).toHaveLength(1);
			await items[0]["text/plain"];
		});
		vi.stubGlobal("ClipboardItem", FakeClipboardItem);
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		stubClipboard({ writeText: vi.fn(), write });
		await user.click(screen.getByRole("menuitem", { name: "Copy as Markdown" }));

		// The user gesture ends with the click: the write must already be under way while the report is still being fetched.
		expect(write).toHaveBeenCalledTimes(1);
		expect(screen.queryByText("Copied as Markdown")).not.toBeInTheDocument();
		answer(new Response(report));
		expect(await screen.findByText("Copied as Markdown")).toBeInTheDocument();
		expect(await readBlob(await items[0]["text/plain"])).toBe(report);
		expect(navigator.clipboard.writeText).not.toHaveBeenCalled();
	});

	it("copies through a selected textarea when the page has no clipboard API", async () => {
		answerReport();
		vi.stubGlobal("ClipboardItem", undefined);
		let copied = "";
		let selected = false;
		const execCommand = vi.fn((command: string) => {
			const area = document.activeElement as HTMLTextAreaElement;
			copied = area.value;
			selected = area.selectionStart === 0 && area.selectionEnd === area.value.length;
			return command === "copy";
		});
		Object.defineProperty(document, "execCommand", { value: execCommand, configurable: true });
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		removeClipboard();
		await user.click(screen.getByRole("menuitem", { name: "Copy as Markdown" }));

		expect(await screen.findByText("Copied as Markdown")).toBeInTheDocument();
		expect(execCommand).toHaveBeenCalledTimes(1);
		expect(execCommand).toHaveBeenCalledWith("copy");
		expect(copied).toBe(report);
		expect(selected).toBe(true);
		expect(document.querySelector("textarea")).toBeNull();
	});

	it("says copying needs HTTPS when the browser refuses the legacy copy", async () => {
		answerReport();
		vi.stubGlobal("ClipboardItem", undefined);
		Object.defineProperty(document, "execCommand", { value: vi.fn(() => false), configurable: true });
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		removeClipboard();
		await user.click(screen.getByRole("menuitem", { name: "Copy as Markdown" }));

		const status = await screen.findByText("Copying needs HTTPS or localhost; use Download Markdown");
		expect(status).toHaveClass("text-bad");
		expect(screen.queryByText(/Export failed/)).toBeNull();
		expect(document.querySelector("textarea")).toBeNull();
	});

	it("says copying needs HTTPS when there is no copy command either", async () => {
		answerReport();
		vi.stubGlobal("ClipboardItem", undefined);
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		removeClipboard();
		await user.click(screen.getByRole("menuitem", { name: "Copy as Markdown" }));

		const status = await screen.findByText("Copying needs HTTPS or localhost; use Download Markdown");
		expect(status).toHaveClass("text-bad");
		expect(screen.queryByText(/Export failed/)).toBeNull();
		expect(document.querySelector("textarea")).toBeNull();
	});

	it("says copying needs HTTPS when the copy command throws", async () => {
		answerReport();
		vi.stubGlobal("ClipboardItem", undefined);
		Object.defineProperty(document, "execCommand", {
			value: vi.fn(() => {
				throw new Error("refused");
			}),
			configurable: true,
		});
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		removeClipboard();
		await user.click(screen.getByRole("menuitem", { name: "Copy as Markdown" }));

		const status = await screen.findByText("Copying needs HTTPS or localhost; use Download Markdown");
		expect(status).toHaveClass("text-bad");
		expect(screen.queryByText(/Export failed/)).toBeNull();
		expect(document.querySelector("textarea")).toBeNull();
	});

	it("clears the previous outcome when a new export starts", async () => {
		answerReport();
		vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		await user.click(screen.getByRole("menuitem", { name: "Download Markdown" }));
		expect(await screen.findByText("Downloaded autonomics-2026-09-12-2026-12-10.md")).toBeInTheDocument();

		vi.spyOn(globalThis, "fetch").mockImplementation(() => new Promise<Response>(() => undefined));
		await user.click(screen.getByRole("button", { name: "Export as Markdown" }));
		await user.click(screen.getByRole("menuitem", { name: "Download Markdown" }));

		expect(screen.getByRole("status")).toBeEmptyDOMElement();
	});

	it("says the export failed when the API answers 503", async () => {
		vi.spyOn(globalThis, "fetch").mockImplementation(async () => new Response(JSON.stringify({ title: "No database is configured." }), { status: 503 }));
		renderWithProviders(<ExportMenu />, url);

		const user = await openMenu();
		await user.click(screen.getByRole("menuitem", { name: "Download Markdown" }));

		expect(await screen.findByText("Export failed: No database is configured.")).toBeInTheDocument();
		expect(URL.createObjectURL).not.toHaveBeenCalled();
	});

	it("disables the trigger with the offline title when the server cannot be reached", () => {
		renderWithProviders(<ExportMenu />, url);

		act(() => {
			reportServerUnreachable();
		});

		const trigger = screen.getByRole("button", { name: "Export as Markdown" });
		expect(trigger).toBeDisabled();
		expect(trigger).toHaveAttribute("title", OFFLINE_TITLE);

		act(() => {
			reportServerReachable();
		});
	});
});
