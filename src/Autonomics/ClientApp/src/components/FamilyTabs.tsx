import { useRef } from "react";
import { useEdgeFade } from "../shell/useEdgeFade";

interface FamilyTab {
	readonly id: string;
	readonly label: string;
}

interface FamilyTabsProps {
	/** The accessible name of the group. */
	label: string;
	tabs: readonly FamilyTab[];
	value: string;
	onChange: (id: string) => void;
}

/** One scrolling row of toggle buttons, one pressed (boxed on a phone, underlined from `sm`); the selection lives with the caller (the URL). */
export function FamilyTabs({ label, tabs, value, onChange }: FamilyTabsProps) {
	const row = useRef<HTMLDivElement>(null);
	const moreRight = useEdgeFade(row, '[aria-pressed="true"]', value);

	return (
		<div className="relative">
			<div ref={row} role="group" aria-label={label} className="flex [scrollbar-width:none] flex-nowrap gap-2 overflow-x-auto sm:gap-1 [&::-webkit-scrollbar]:hidden">
				{tabs.map((tab) => (
					<button
						key={tab.id}
						type="button"
						aria-pressed={tab.id === value}
						onClick={() => onChange(tab.id)}
						className={`focus-visible:outline-brand h-11 shrink-0 rounded-md border px-4 text-sm font-medium whitespace-nowrap outline-none focus-visible:outline-2 sm:rounded-none sm:border-0 sm:border-b-2 sm:bg-transparent sm:px-3 ${tab.id === value ? "border-brand bg-brand text-background sm:border-brand sm:text-primary" : "border-hairline bg-surface text-secondary hover:bg-surface-muted sm:text-muted sm:hover:text-primary sm:border-transparent"}`}
					>
						{tab.label}
					</button>
				))}
			</div>
			{moreRight && <div aria-hidden="true" data-testid="tabs-more" className="from-background pointer-events-none absolute inset-y-0 right-0 w-10 bg-linear-to-l to-transparent sm:hidden" />}
		</div>
	);
}
