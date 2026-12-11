import { ArrowDown, ArrowUp, Pencil, Plus, Trash2 } from "lucide-react";
import { useState, type ReactNode } from "react";
import { WORKOUT_TYPES } from "../api/types";
import type { FieldErrors } from "./form";
import { SettingsCard } from "./SettingsCard";
import { blankRule, moveRule, numberRuleFields, ruleInputId, rulePath, ruleSummary, type RuleDraft, type RuleField, type StructuredChoice } from "./rules";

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
	/** The visible label; `(rule n)` follows it in an sr-only span so the input keeps a unique name. */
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
				<span className="sr-only"> (rule {index + 1})</span>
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
	// Which rules the user opened, kept in step with every move, removal and addition so it follows the rule, not the index.
	const [opened, setOpened] = useState<boolean[]>([]);
	const flags = rules.map((_, index) => opened[index] ?? false);
	const update = (index: number, field: RuleField, value: string) => onChange(rules.map((rule, at) => (at === index ? { ...rule, [field]: value } : rule)));
	const hasError = (index: number) => Object.keys(errors).some((key) => key.startsWith(`runClassification.rules[${index}].`));

	const toggle = (index: number) => setOpened(flags.map((flag, at) => (at === index ? !flag : flag)));
	const move = (index: number, offset: -1 | 1) => {
		setOpened(moveRule(flags, index, offset));
		onChange(moveRule(rules, index, offset));
	};
	const remove = (index: number) => {
		setOpened(flags.filter((_, at) => at !== index));
		onChange(rules.filter((_, at) => at !== index));
	};
	const add = () => {
		setOpened([...flags, true]);
		onChange([...rules, blankRule()]);
	};

	return (
		<SettingsCard
			as="fieldset"
			title="Run classification"
			description="Rules run top to bottom: the first match wins, and unmatched runs become other. Save appears at the bottom when something changed; applied when activities are reprocessed."
		>
			<ol className="flex flex-col gap-4">
				{rules.map((rule, index) => {
					const error = (field: RuleField) => errors[rulePath(index, field)];
					const expanded = flags[index] || hasError(index);
					const fieldsId = `rule-${index}-fields`;
					return (
						<li key={index} aria-label={`Rule ${index + 1}`} className="border-hairline-strong flex flex-col gap-4 rounded-lg border p-4">
							<div className="flex flex-wrap items-center justify-between gap-2">
								<div className="min-w-0 flex-1 basis-48">
									<h3 className="truncate text-sm font-medium tabular-nums">
										Rule {index + 1} · {rule.name.trim() === "" ? "unnamed" : rule.name} · {rule.workoutType}
									</h3>
									<p className="text-muted truncate text-xs">{ruleSummary(rule)}</p>
								</div>
								<div className="flex gap-2">
									<button type="button" aria-label={`Move rule ${index + 1} up`} disabled={index === 0} onClick={() => move(index, -1)} className={iconButton}>
										<ArrowUp aria-hidden className="size-4" />
									</button>
									<button type="button" aria-label={`Move rule ${index + 1} down`} disabled={index === rules.length - 1} onClick={() => move(index, 1)} className={iconButton}>
										<ArrowDown aria-hidden className="size-4" />
									</button>
									<button type="button" aria-label={`Edit rule ${index + 1}`} aria-expanded={expanded} aria-controls={fieldsId} onClick={() => toggle(index)} className={iconButton}>
										<Pencil aria-hidden className="size-4" />
									</button>
									<button type="button" aria-label={`Remove rule ${index + 1}`} onClick={() => remove(index)} className={iconButton}>
										<Trash2 aria-hidden className="size-4" />
									</button>
								</div>
							</div>
							{expanded && (
								<div id={fieldsId} className="grid items-end gap-4 sm:grid-cols-2 lg:grid-cols-4">
									<Field index={index} field="name" label="Name" error={error("name")}>
										{(p) => (
											<input id={p.id} type="text" value={rule.name} aria-invalid={p.invalid} aria-describedby={p.describedBy} onChange={(event) => update(index, "name", event.target.value)} className={p.className} />
										)}
									</Field>
									<Field index={index} field="workoutType" label="Workout type" error={error("workoutType")}>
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
									<Field index={index} field="typeKeys" label="Type keys" error={error("typeKeys")}>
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
									<Field index={index} field="structuredWorkout" label="Structured workout" error={error("structuredWorkout")}>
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
										<Field key={field.key} index={index} field={field.key} label={field.label} error={error(field.key)}>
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
									<Field index={index} field="namePattern" label="Name regex" error={error("namePattern")}>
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
							)}
						</li>
					);
				})}
			</ol>
			<button type="button" aria-label="Add rule" onClick={add} className={`${iconButton} gap-2 self-start px-4 text-sm`}>
				<Plus aria-hidden className="size-4" />
				Add rule
			</button>
		</SettingsCard>
	);
}
