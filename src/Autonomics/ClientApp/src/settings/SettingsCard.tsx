import { useId, type ReactNode } from "react";

export interface SettingsCardProps {
	title: string;
	description?: ReactNode;
	/** `fieldset` names a group of inputs through its legend; `section` is a plain region named by its heading. */
	as: "fieldset" | "section";
	children: ReactNode;
}

const card = "border-hairline bg-surface rounded-lg border p-4";

/** One Settings card: the same in-card `h2` title for every section, with an optional muted description above the body. */
export function SettingsCard({ title, description, as, children }: SettingsCardProps) {
	const headingId = useId();
	const body = (
		<>
			{description !== undefined && <p className="text-muted text-sm">{description}</p>}
			{children}
		</>
	);

	if (as === "fieldset") {
		return (
			<fieldset className={card}>
				<legend className="float-left w-full">
					<h2 className="text-lg font-semibold">{title}</h2>
				</legend>
				<div className="clear-left flex flex-col gap-4 pt-4">{body}</div>
			</fieldset>
		);
	}

	return (
		<section aria-labelledby={headingId} className={`${card} flex flex-col gap-4`}>
			<h2 id={headingId} className="text-lg font-semibold">
				{title}
			</h2>
			{body}
		</section>
	);
}
