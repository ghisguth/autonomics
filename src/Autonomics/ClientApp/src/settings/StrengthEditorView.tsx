import { Plus, Trash2 } from "lucide-react";
import type { FieldErrors } from "./form";
import { blankStrength, strengthInputId, strengthPath, type StrengthDraft, type StrengthField } from "./strength";
import { SettingsCard } from "./SettingsCard";

export interface StrengthEditorViewProps {
	exercises: readonly StrengthDraft[];
	errors: FieldErrors;
	onChange: (exercises: StrengthDraft[]) => void;
}

const control = "bg-surface h-11 rounded-md border px-3 text-sm";
const iconButton = "border-hairline-strong bg-surface text-secondary inline-flex min-h-11 min-w-11 items-center justify-center rounded-md border disabled:cursor-not-allowed disabled:opacity-50";

/** The per-exercise rep ranges of the double-progression advisor, edited on /settings; /strength stays read-only and shows the verdicts. */
export function StrengthEditorView({ exercises, errors, onChange }: StrengthEditorViewProps) {
	const update = (index: number, field: StrengthField, value: string) => onChange(exercises.map((draft, at) => (at === index ? { ...draft, [field]: value } : draft)));
	const remove = (index: number) => onChange(exercises.filter((_, at) => at !== index));
	const add = () => onChange([...exercises, blankStrength()]);

	const field = (index: number, name: StrengthField, label: string, type: "text" | "number", extra?: { placeholder?: string; help?: string }) => {
		const id = strengthInputId(index, name);
		const error = errors[strengthPath(index, name)];
		const describedBy = [extra?.help === undefined ? null : `${id}-help`, error === undefined ? null : `${id}-error`].filter((part) => part !== null).join(" ");
		return (
			<div className="flex flex-col gap-1">
				<label htmlFor={id} className="text-secondary text-sm">
					{label}
					<span className="sr-only"> ({index + 1})</span>
				</label>
				<input
					id={id}
					type={type}
					step={type === "number" && name !== "minReps" && name !== "maxReps" ? "any" : "1"}
					placeholder={extra?.placeholder}
					value={exercises[index][name]}
					aria-invalid={error !== undefined}
					aria-describedby={describedBy === "" ? undefined : describedBy}
					onChange={(event) => update(index, name, event.target.value)}
					className={`${control} ${type === "number" ? "tabular-nums" : ""} ${error === undefined ? "border-hairline-strong" : "border-bad"}`}
				/>
				{extra?.help !== undefined && (
					<p id={`${id}-help`} className="text-muted text-xs">
						{extra.help}
					</p>
				)}
				{error !== undefined && (
					<p id={`${id}-error`} className="text-bad text-xs">
						{error}
					</p>
				)}
			</div>
		);
	};

	return (
		<SettingsCard
			as="fieldset"
			title="Strength progression"
			description="The advisor reads the working sets of each exercise's latest session: add load when every set reaches the top of the rep range, hold mid-range, too light two reps over it. The watch records no RIR, so the ≤1 RIR check stays yours. The exercise name must match the name the Strength page's matrix shows."
		>
			{exercises.length > 0 && (
				<ol className="flex flex-col gap-4">
					{exercises.map((_, index) => (
						<li key={index} aria-label={`Exercise ${index + 1}`} className="border-hairline-strong grid items-start gap-4 rounded-lg border p-4 sm:grid-cols-2 lg:grid-cols-5">
							{field(index, "exercise", "Exercise", "text", { placeholder: "Leg Press" })}
							{field(index, "minReps", "Min reps", "number")}
							{field(index, "maxReps", "Max reps", "number")}
							{field(index, "incrementKg", "Increment kg", "number", { placeholder: "optional", help: "The step an add-load or too-light verdict suggests; empty suggests none" })}
							<div className="flex min-h-11 items-center justify-end">
								<button type="button" aria-label={`Remove exercise ${index + 1}`} onClick={() => remove(index)} className={iconButton}>
									<Trash2 aria-hidden className="size-4" />
								</button>
							</div>
						</li>
					))}
				</ol>
			)}
			{exercises.length === 0 && <p className="text-muted text-sm">No exercise has a rep range yet; the Strength page shows no advice until one does.</p>}
			<button type="button" aria-label="Add exercise" onClick={add} className={`${iconButton} gap-2 self-start px-4 text-sm`}>
				<Plus aria-hidden className="size-4" />
				Add exercise
			</button>
		</SettingsCard>
	);
}
