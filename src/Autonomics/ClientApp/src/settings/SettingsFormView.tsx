import { Check, RefreshCw } from "lucide-react";
import type { FormEvent } from "react";
import { targetFields, targetPath, throttleGroups, throttlePath, type FieldKind } from "./fields";
import type { FieldErrors, FormValues } from "./form";
import type { RuleDraft } from "./rules";
import { RunRulesEditorView } from "./RunRulesEditorView";
import { SettingsCard } from "./SettingsCard";

export const SETTINGS_FORM_ID = "settings-form";

export interface SettingsFormViewProps {
	values: FormValues;
	rules: readonly RuleDraft[];
	errors: FieldErrors;
	/** The last save went through: shows the outcome line. */
	saved: boolean;
	/** The saved request changed the run rules, which apply only after a reprocess. */
	rulesChanged: boolean;
	reprocess: { running: boolean; activityRows: number | null; error: string | null; onRun: () => void };
	onChange: (id: string, value: string) => void;
	onRulesChange: (rules: RuleDraft[]) => void;
	onSubmit: () => void;
}

interface InputProps {
	id: string;
	label: string;
	kind: FieldKind;
	value: string;
	error: string | undefined;
	help?: string;
	onChange: (id: string, value: string) => void;
}

function NumberField({ id, label, kind, value, error, help, onChange }: InputProps) {
	const describedBy = [help === undefined ? null : `${id}-help`, error === undefined ? null : `${id}-error`].filter((part) => part !== null).join(" ");
	return (
		<div className="flex flex-col gap-1">
			<label htmlFor={id} className="text-secondary text-sm">
				{label}
			</label>
			{help !== undefined && (
				<p id={`${id}-help`} className="text-muted text-xs">
					{help}
				</p>
			)}
			<input
				id={id}
				type="number"
				step={kind === "int" ? "1" : "any"}
				value={value}
				aria-invalid={error !== undefined}
				aria-describedby={describedBy === "" ? undefined : describedBy}
				onChange={(event) => onChange(id, event.target.value)}
				className={`bg-surface h-11 rounded-md border px-3 text-sm tabular-nums ${error === undefined ? "border-hairline-strong" : "border-bad"}`}
			/>
			{error !== undefined && (
				<p id={`${id}-error`} className="text-bad text-xs">
					{error}
				</p>
			)}
		</div>
	);
}

/** The settings form: throttle thresholds, run-classification rules and personal targets, saved from the sticky bar; the outcome of a save is the last line. */
export function SettingsFormView({ values, rules, errors, saved, rulesChanged, reprocess, onChange, onRulesChange, onSubmit }: SettingsFormViewProps) {
	const submit = (event: FormEvent) => {
		event.preventDefault();
		onSubmit();
	};

	return (
		<form id={SETTINGS_FORM_ID} noValidate onSubmit={submit} className="flex flex-col gap-6">
			<SettingsCard as="fieldset" title="Readiness Throttle">
				{throttleGroups.map((group) => (
					<div key={group.title}>
						<h3 className="text-muted mb-2 text-sm font-medium">{group.title}</h3>
						<div className="grid items-end gap-4 sm:grid-cols-2 lg:grid-cols-4">
							{group.fields.map((field) => {
								const id = throttlePath(field.key);
								return <NumberField key={id} id={id} label={field.label} kind={field.kind} value={values[id]} error={errors[id]} help={field.help} onChange={onChange} />;
							})}
						</div>
					</div>
				))}
			</SettingsCard>
			<SettingsCard as="fieldset" title="Personal targets">
				<div className="grid items-end gap-4 sm:grid-cols-3">
					{targetFields.map((field) => {
						const id = targetPath(field.key);
						return <NumberField key={id} id={id} label={field.label} kind="decimal" value={values[id]} error={errors[id]} onChange={onChange} />;
					})}
				</div>
			</SettingsCard>
			<RunRulesEditorView rules={rules} errors={errors} onChange={onRulesChange} />
			{saved && (
				<div className="flex flex-wrap items-center gap-4">
					<p role="status" className="text-good inline-flex items-center gap-1 text-sm">
						<Check aria-hidden className="size-4" />
						Settings saved
					</p>
					{rulesChanged && (
						<>
							<p className="text-muted text-sm">Run rules apply after a reprocess</p>
							<button
								type="button"
								disabled={reprocess.running}
								onClick={reprocess.onRun}
								className="border-hairline-strong bg-surface text-primary focus-visible:outline-brand inline-flex h-11 items-center gap-2 rounded-md border px-4 text-sm font-medium outline-none focus-visible:outline-2 disabled:cursor-not-allowed disabled:opacity-50"
							>
								<RefreshCw aria-hidden className="size-4" />
								{reprocess.running ? "Reprocessing…" : "Reprocess activities"}
							</button>
							{reprocess.activityRows !== null && (
								<p role="status" className="text-good inline-flex items-center gap-1 text-sm tabular-nums">
									<Check aria-hidden className="size-4" />
									Reprocessed {reprocess.activityRows} activities
								</p>
							)}
							{reprocess.error !== null && (
								<p role="alert" className="text-bad text-sm">
									{reprocess.error}
								</p>
							)}
						</>
					)}
				</div>
			)}
		</form>
	);
}
