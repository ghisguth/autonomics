import * as DropdownMenu from "@radix-ui/react-dropdown-menu";
import { Copy, Download, FileDown } from "lucide-react";
import { useState } from "react";
import { describeError, exportFileName, fetchMarkdownExport } from "../api/client";
import { useDateRange } from "../dateRange/useDateRange";
import { OFFLINE_TITLE, useOnlineStatus } from "../offline/useOnlineStatus";

interface Outcome {
	readonly text: string;
	readonly failed: boolean;
}

const RevokeDelayMs = 1000;

const CopyUnavailableMessage = "Copying needs HTTPS or localhost; use Download Markdown";

/** No way to reach the clipboard from this page: no Clipboard API (plain HTTP) and the legacy copy was refused. */
class CopyUnavailableError extends Error {}

/** The legacy copy: select the text in an off-screen textarea and run the copy command. True when it copied. */
function copyWithTextarea(value: string): boolean {
	if (typeof document.execCommand !== "function") {
		return false;
	}
	const area = document.createElement("textarea");
	area.value = value;
	area.setAttribute("readonly", "");
	area.style.position = "fixed";
	area.style.top = "0";
	area.style.left = "0";
	area.style.opacity = "0";
	document.body.append(area);
	area.focus({ preventScroll: true });
	area.select();
	area.setSelectionRange(0, value.length);
	try {
		return document.execCommand("copy");
	} catch {
		return false;
	} finally {
		area.remove();
	}
}

/** Saves text as a file through a temporary anchor, the one way a download starts without navigating. */
function saveAsFile(text: string, fileName: string) {
	const href = URL.createObjectURL(new Blob([text], { type: "text/markdown;charset=utf-8" }));
	const anchor = document.createElement("a");
	anchor.href = href;
	anchor.download = fileName;
	document.body.append(anchor);
	anchor.click();
	anchor.remove();
	// Not in the same tick as the click: WebKit starts reading the object URL after it.
	setTimeout(() => URL.revokeObjectURL(href), RevokeDelayMs);
}

/**
 * Puts the report on the clipboard. Where `ClipboardItem` exists the item holds the promise of the text and is written
 * synchronously, inside the click: Safari drops the user gesture across an awaited fetch. Outside a secure context
 * there is no Clipboard API, so it falls back to the legacy copy, which browsers may refuse after the fetch (Safari
 * does).
 */
async function copyText(text: Promise<string>) {
	if (typeof ClipboardItem !== "undefined" && typeof navigator.clipboard?.write === "function") {
		const blob = text.then((value) => new Blob([value], { type: "text/plain" }));
		await navigator.clipboard.write([new ClipboardItem({ "text/plain": blob })]);
		return;
	}

	if (typeof navigator.clipboard?.writeText === "function") {
		await navigator.clipboard.writeText(await text);
		return;
	}

	if (!copyWithTextarea(await text)) {
		throw new CopyUnavailableError(CopyUnavailableMessage);
	}
}

const itemClass = "text-primary data-[highlighted]:bg-surface-muted data-[disabled]:opacity-50 flex h-11 cursor-pointer items-center gap-2 rounded px-3 text-sm outline-none select-none sm:h-9";

/** "Export as Markdown": the current range as a Markdown report for an agent chat, downloaded or copied. */
export function ExportMenu() {
	const online = useOnlineStatus();
	const { from, to } = useDateRange();
	const [outcome, setOutcome] = useState<Outcome | null>(null);
	const [pending, setPending] = useState(false);

	const run = async (action: () => Promise<string>) => {
		if (pending) {
			return;
		}

		setPending(true);
		setOutcome(null);
		try {
			setOutcome({ text: await action(), failed: false });
		} catch (error) {
			const text = error instanceof CopyUnavailableError ? error.message : `Export failed: ${describeError(error)}`;
			setOutcome({ text, failed: true });
		} finally {
			setPending(false);
		}
	};

	const download = () =>
		run(async () => {
			const fileName = exportFileName(from, to);
			saveAsFile(await fetchMarkdownExport(from, to), fileName);
			return `Downloaded ${fileName}`;
		});

	const copy = () =>
		run(async () => {
			await copyText(fetchMarkdownExport(from, to));
			return "Copied as Markdown";
		});

	return (
		<div className="flex items-center gap-2 max-sm:contents">
			<DropdownMenu.Root>
				<DropdownMenu.Trigger asChild>
					<button
						type="button"
						aria-label="Export as Markdown"
						disabled={!online || pending}
						title={online ? "Export as Markdown" : OFFLINE_TITLE}
						className="text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-md outline-none focus-visible:outline-2 disabled:opacity-50 sm:h-9 sm:w-9"
					>
						<Download className="h-4 w-4" aria-hidden />
					</button>
				</DropdownMenu.Trigger>
				<DropdownMenu.Portal>
					<DropdownMenu.Content align="end" sideOffset={4} className="border-hairline bg-surface z-50 min-w-48 rounded-md border p-1 shadow-md">
						<DropdownMenu.Item className={itemClass} disabled={pending} onSelect={() => void download()}>
							<FileDown className="h-4 w-4" aria-hidden />
							Download Markdown
						</DropdownMenu.Item>
						<DropdownMenu.Item className={itemClass} disabled={pending} onSelect={() => void copy()}>
							<Copy className="h-4 w-4" aria-hidden />
							Copy as Markdown
						</DropdownMenu.Item>
					</DropdownMenu.Content>
				</DropdownMenu.Portal>
			</DropdownMenu.Root>
			<p role="status" title={outcome?.text} className={`text-xs max-sm:order-last max-sm:basis-full sm:max-w-56 sm:truncate ${outcome?.failed ? "text-bad" : "text-muted"}`}>
				{outcome?.text}
			</p>
		</div>
	);
}
