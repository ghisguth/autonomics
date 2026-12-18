import { Plus, Trash2 } from "lucide-react";
import type { FieldErrors } from "./form";
import { SettingsCard } from "./SettingsCard";
import { WAVE_WEEKS_HELP, blankCalendar, calendarInputId, calendarPath, type CalendarDraft, type CalendarField } from "./trainingCalendar";

export interface TrainingCalendarEditorViewProps {
	blocks: readonly CalendarDraft[];
	errors: FieldErrors;
	onChange: (blocks: CalendarDraft[]) => void;
}

const control = "bg-surface h-11 rounded-md border px-3 text-sm";
const iconButton = "border-hairline-strong bg-surface text-secondary inline-flex min-h-11 min-w-11 items-center justify-center rounded-md border disabled:cursor-not-allowed disabled:opacity-50";

/** The training blocks, their waves and the re-test dates on /settings; the Summary card and the Throttle read them back. */
export function TrainingCalendarEditorView({ blocks, errors, onChange }: TrainingCalendarEditorViewProps) {
	const update = (index: number, field: CalendarField, value: string) => onChange(blocks.map((draft, at) => (at === index ? { ...draft, [field]: value } : draft)));
	const remove = (index: number) => onChange(blocks.filter((_, at) => at !== index));
	const add = () => onChange([...blocks, blankCalendar()]);

	const field = (index: number, name: CalendarField, label: string, type: "text" | "date", extra?: { placeholder?: string; help?: string }) => {
		const id = calendarInputId(index, name);
		const error = errors[calendarPath(index, name)];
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
					placeholder={extra?.placeholder}
					value={blocks[index][name]}
					aria-invalid={error !== undefined}
					aria-describedby={describedBy === "" ? undefined : describedBy}
					onChange={(event) => update(index, name, event.target.value)}
					className={`${control} ${error === undefined ? "border-hairline-strong" : "border-bad"}`}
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
			title="Training calendar"
			description="The blocks with their dates, an optional re-test date inside the block, and an optional wave of week types that repeats from the block's first day. A deload week softens the Readiness Throttle's strength guidance to 2 sets at 3–4 RIR."
		>
			{blocks.length > 0 && (
				<ol className="flex flex-col gap-4">
					{blocks.map((_, index) => (
						<li key={index} aria-label={`Block ${index + 1}`} className="border-hairline-strong grid items-start gap-4 rounded-lg border p-4 sm:grid-cols-2 lg:grid-cols-6">
							{field(index, "name", "Name", "text", { placeholder: "Spring base" })}
							{field(index, "startDate", "Start", "date")}
							{field(index, "endDate", "End", "date")}
							{field(index, "retestDate", "Re-test", "date", { help: "Optional; inside the block" })}
							{field(index, "waveWeeks", "Wave weeks", "text", { placeholder: "optional", help: WAVE_WEEKS_HELP })}
							<div className="flex min-h-11 items-center justify-end">
								<button type="button" aria-label={`Remove block ${index + 1}`} onClick={() => remove(index)} className={iconButton}>
									<Trash2 aria-hidden className="size-4" />
								</button>
							</div>
						</li>
					))}
				</ol>
			)}
			{blocks.length === 0 && <p className="text-muted text-sm">No block is configured yet; the Summary shows no block card and the Throttle keeps its full strength guidance.</p>}
			<button type="button" aria-label="Add block" onClick={add} className={`${iconButton} gap-2 self-start px-4 text-sm`}>
				<Plus aria-hidden className="size-4" />
				Add block
			</button>
		</SettingsCard>
	);
}
