import { ArrowDown, ArrowUp, Plus, Trash2 } from "lucide-react";
import type { ReactNode } from "react";
import { WORKOUT_TYPES } from "../api/types";
import type { FieldErrors } from "./form";
import { blankRule, moveRule, numberRuleFields, ruleInputId, rulePath, type RuleDraft, type RuleField, type StructuredChoice } from "./rules";

export interface RunRulesEditorViewProps {
	rules: readonly RuleDraft[];
	errors: FieldErrors;
	onChange: (rules: RuleDraft[]) => void;
}

const control = "bg-surface h-11 rounded-md border px-3 text-sm";
const iconButton = "border-hairline-strong bg-surface text-secondary inline-flex min-h-11 min-w-11 items-center justify-center rounded-md border disabled:cursor-not-allowed disabled:opacity-50";

interface FieldProps {
	index: number;
	field: RuleField;
	label: string;
	error: string | undefined;
	children: (props: { id: string; invalid: boolean; describedBy: string | undefined; className: string }) => ReactNode;
}

function Field({ index, field, label, error, children }: FieldProps) {
	const id = ruleInputId(index, field);
	return (
		<div className="flex flex-col gap-1">
			<label htmlFor={id} className="text-secondary text-sm">
				{label}
			</label>
			{children({ id, invalid: error !== undefined, describedBy: error === undefined ? undefined : `${id}-error`, className: `${control} ${error === undefined ? "border-hairline-strong" : "border-bad"}` })}
			{error !== undefined && (
				<p id={`${id}-error`} className="text-bad text-xs">
					{error}
				</p>
			)}
		</div>
	);
}

const structuredLabels: Record<StructuredChoice, string> = { any: "Any", structured: "Structured", unstructured: "Unstructured" };

/** The ordered run-classification rules: the first rule that matches a run names its workout type, the rest become other. */
export function RunRulesEditorView({ rules, errors, onChange }: RunRulesEditorViewProps) {
	const update = (index: number, field: RuleField, value: string) => onChange(rules.map((rule, at) => (at === index ? { ...rule, [field]: value } : rule)));

	return (
		<fieldset className="border-hairline bg-surface rounded-lg border p-4">
			<legend className="px-2 text-lg font-semibold">Run classification</legend>
			<p className="text-muted mb-4 text-sm">Rules run top to bottom: the first match wins, and unmatched runs become other. Saved with the Save button below; applied at the next activities reprocess.</p>
			<ol className="flex flex-col gap-4">
				{rules.map((rule, index) => {
					const error = (field: RuleField) => errors[rulePath(index, field)];
					return (
						<li key={index} aria-label={`Rule ${index + 1}`} className="border-hairline-strong flex flex-col gap-4 rounded-lg border p-4">
							<div className="flex flex-wrap items-center justify-between gap-2">
								<h3 className="text-sm font-medium tabular-nums">Rule {index + 1}</h3>
								<div className="flex gap-2">
									<button type="button" aria-label={`Move rule ${index + 1} up`} disabled={index === 0} onClick={() => onChange(moveRule(rules, index, -1))} className={iconButton}>
										<ArrowUp aria-hidden className="size-4" />
									</button>
									<button type="button" aria-label={`Move rule ${index + 1} down`} disabled={index === rules.length - 1} onClick={() => onChange(moveRule(rules, index, 1))} className={iconButton}>
										<ArrowDown aria-hidden className="size-4" />
									</button>
									<button type="button" aria-label={`Remove rule ${index + 1}`} onClick={() => onChange(rules.filter((_, at) => at !== index))} className={iconButton}>
										<Trash2 aria-hidden className="size-4" />
									</button>
								</div>
							</div>
							<div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
								<Field index={index} field="name" label={`Name (rule ${index + 1})`} error={error("name")}>
									{(p) => <input id={p.id} type="text" value={rule.name} aria-invalid={p.invalid} aria-describedby={p.describedBy} onChange={(event) => update(index, "name", event.target.value)} className={p.className} />}
								</Field>
								<Field index={index} field="workoutType" label={`Workout type (rule ${index + 1})`} error={error("workoutType")}>
									{(p) => (
										<select id={p.id} value={rule.workoutType} aria-invalid={p.invalid} aria-describedby={p.describedBy} onChange={(event) => update(index, "workoutType", event.target.value)} className={p.className}>
											{WORKOUT_TYPES.map((type) => (
												<option key={type} value={type}>
													{type}
												</option>
											))}
										</select>
									)}
								</Field>
								<Field index={index} field="typeKeys" label={`Type keys (rule ${index + 1})`} error={error("typeKeys")}>
									{(p) => (
										<input
											id={p.id}
											type="text"
											placeholder="any run"
											value={rule.typeKeys}
											aria-invalid={p.invalid}
											aria-describedby={p.describedBy}
											onChange={(event) => update(index, "typeKeys", event.target.value)}
											className={p.className}
										/>
									)}
								</Field>
								<Field index={index} field="structuredWorkout" label={`Structured workout (rule ${index + 1})`} error={error("structuredWorkout")}>
									{(p) => (
										<select
											id={p.id}
											value={rule.structuredWorkout}
											aria-invalid={p.invalid}
											aria-describedby={p.describedBy}
											onChange={(event) => update(index, "structuredWorkout", event.target.value)}
											className={p.className}
										>
											{(Object.keys(structuredLabels) as StructuredChoice[]).map((choice) => (
												<option key={choice} value={choice}>
													{structuredLabels[choice]}
												</option>
											))}
										</select>
									)}
								</Field>
								{numberRuleFields.map((field) => (
									<Field key={field.key} index={index} field={field.key} label={`${field.label} (rule ${index + 1})`} error={error(field.key)}>
										{(p) => (
											<input
												id={p.id}
												type="number"
												step={field.kind === "int" ? "1" : "any"}
												value={rule[field.key]}
												aria-invalid={p.invalid}
												aria-describedby={p.describedBy}
												onChange={(event) => update(index, field.key, event.target.value)}
												className={`${p.className} tabular-nums`}
											/>
										)}
									</Field>
								))}
								<Field index={index} field="namePattern" label={`Name regex (rule ${index + 1})`} error={error("namePattern")}>
									{(p) => (
										<input
											id={p.id}
											type="text"
											value={rule.namePattern}
											aria-invalid={p.invalid}
											aria-describedby={p.describedBy}
											onChange={(event) => update(index, "namePattern", event.target.value)}
											className={p.className}
										/>
									)}
								</Field>
							</div>
						</li>
					);
				})}
			</ol>
			<button type="button" aria-label="Add rule" onClick={() => onChange([...rules, blankRule()])} className={`${iconButton} mt-4 gap-2 px-4 text-sm`}>
				<Plus aria-hidden className="size-4" />
				Add rule
			</button>
		</fieldset>
	);
}
