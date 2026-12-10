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

/** A row of toggle buttons, one pressed; the selection lives with the caller (the URL). */
export function FamilyTabs({ label, tabs, value, onChange }: FamilyTabsProps) {
	return (
		<div role="group" aria-label={label} className="flex flex-wrap gap-2">
			{tabs.map((tab) => (
				<button
					key={tab.id}
					type="button"
					aria-pressed={tab.id === value}
					onClick={() => onChange(tab.id)}
					className={`h-11 rounded-md border px-4 text-sm font-medium ${tab.id === value ? "border-brand bg-brand text-background" : "border-hairline bg-surface text-secondary hover:bg-surface-muted"}`}
				>
					{tab.label}
				</button>
			))}
		</div>
	);
}
