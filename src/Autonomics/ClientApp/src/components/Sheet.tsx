import * as Dialog from "@radix-ui/react-dialog";
import { X } from "lucide-react";
import type { ReactNode } from "react";

/** The scrim every dialog in the app sits on. The class string stays literal here so Tailwind 4 sees it; a consumer passes it as is, never concatenated. */
export const overlayClass = "bg-scrim fixed inset-0 z-50";

/** The title row at the top of a dialog: its title beside the 44 px Close button. */
export function SheetTitle({ title }: { title: string }) {
	return (
		<div className="flex items-center justify-between gap-2">
			<Dialog.Title className="text-lg font-semibold">{title}</Dialog.Title>
			<Dialog.Close
				aria-label="Close dialog"
				className="text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 items-center justify-center rounded-md outline-none focus-visible:outline-2"
			>
				<X className="h-4 w-4" aria-hidden />
			</Dialog.Close>
		</div>
	);
}

/** The dialog sheet: the scrim overlay and the bottom-sheet content; `className` carries the sheet's own variants (the activity drawer's right panel from `sm`). The class strings stay literal here so Tailwind 4 sees them. */
export function Sheet({ children, className = "" }: { children: ReactNode; className?: string }) {
	return (
		<Dialog.Portal>
			<Dialog.Overlay className={overlayClass} />
			<Dialog.Content aria-describedby={undefined} className={`bg-surface border-hairline text-primary fixed inset-x-0 bottom-0 z-50 flex max-h-[85vh] flex-col gap-4 overflow-y-auto rounded-t-lg border-t p-4 shadow-lg ${className}`}>
				{children}
			</Dialog.Content>
		</Dialog.Portal>
	);
}
