import * as DropdownMenu from "@radix-ui/react-dropdown-menu";
import { Copy, Download, FileDown } from "lucide-react";
import { useState } from "react";
import { describeError, exportFileName, fetchMarkdownExport } from "../api/client";
import { useDateRange } from "../dateRange/useDateRange";

interface Outcome {
	readonly text: string;
	readonly failed: boolean;
}

const RevokeDelayMs = 1000;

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
 * synchronously, inside the click: Safari drops the user gesture across an awaited fetch.
 */
async function copyText(text: Promise<string>) {
	if (typeof ClipboardItem !== "undefined" && typeof navigator.clipboard?.write === "function") {
		const blob = text.then((value) => new Blob([value], { type: "text/plain" }));
		await navigator.clipboard.write([new ClipboardItem({ "text/plain": blob })]);
		return;
	}

	await navigator.clipboard.writeText(await text);
}

const itemClass = "text-primary data-[highlighted]:bg-surface-muted data-[disabled]:opacity-50 flex h-11 cursor-pointer items-center gap-2 rounded px-3 text-sm outline-none select-none sm:h-9";

/** "Export as Markdown": the current range as a Markdown report for an agent chat, downloaded or copied. */
export function ExportMenu() {
	const { from, to } = useDateRange();
	const [outcome, setOutcome] = useState<Outcome | null>(null);
	const [pending, setPending] = useState(false);

	const run = async (action: () => Promise<string>) => {
		if (pending) {
			return;
		}

		setPending(true);
		try {
			setOutcome({ text: await action(), failed: false });
		} catch (error) {
			setOutcome({ text: `Export failed: ${describeError(error)}`, failed: true });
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
						disabled={pending}
						title="Export as Markdown"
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
