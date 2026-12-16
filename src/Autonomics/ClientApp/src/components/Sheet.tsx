import * as Dialog from "@radix-ui/react-dialog";
import type { ReactNode } from "react";

/** The dialog sheet: the scrim overlay and the bottom-sheet content; `className` carries the sheet's own variants (the activity drawer's right panel from `sm`). The class strings stay literal here so Tailwind 4 sees them. */
export function Sheet({ children, className = "" }: { children: ReactNode; className?: string }) {
	return (
		<Dialog.Portal>
			<Dialog.Overlay className="bg-scrim fixed inset-0 z-50" />
			<Dialog.Content aria-describedby={undefined} className={`bg-surface border-hairline text-primary fixed inset-x-0 bottom-0 z-50 flex max-h-[85vh] flex-col gap-4 overflow-y-auto rounded-t-lg border-t p-4 shadow-lg ${className}`}>
				{children}
			</Dialog.Content>
		</Dialog.Portal>
	);
}
