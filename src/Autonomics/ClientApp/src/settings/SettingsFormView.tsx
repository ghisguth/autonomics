import { Check } from "lucide-react";
import type { FormEvent } from "react";
import { DAY_TAGS } from "../api/types";
import { dayTagLabel } from "../format/labels";
import { toggleTag } from "../throttle/dayTags";
import { EXCLUDED_TAGS_ID, cadenceLockFields, cadenceLockPath, targetFields, targetPath, throttleGroups, throttlePath, weeklyTemplateFields, z2ComplianceFields, z2Path, type FieldKind } from "./fields";
import type { FieldErrors, FormValues } from "./form";
import type { RuleDraft } from "./rules";
import type { RouteDraft } from "./routes";
import { RunRulesEditorView } from "./RunRulesEditorView";
import { RoutesEditorView } from "./RoutesEditorView";
import { SettingsCard } from "./SettingsCard";
import { StrengthEditorView } from "./StrengthEditorView";
import type { StrengthDraft } from "./strength";
import { TrainingCalendarEditorView } from "./TrainingCalendarEditorView";
import type { CalendarDraft } from "./trainingCalendar";

export const SETTINGS_FORM_ID = "settings-form";

export interface SettingsFormViewProps {
	values: FormValues;
	rules: readonly RuleDraft[];
	routes: readonly RouteDraft[];
	strength: readonly StrengthDraft[];
	calendar: readonly CalendarDraft[];
	errors: FieldErrors;
	/** The last save went through: shows the outcome line. */
	saved: boolean;
	/** The saved request changed the run rules; the server reprocessed the activities during the save. */
	rulesChanged: boolean;
	onChange: (id: string, value: string) => void;
	onRulesChange: (rules: RuleDraft[]) => void;
	onRoutesChange: (routes: RouteDraft[]) => void;
	onStrengthChange: (exercises: StrengthDraft[]) => void;
	onCalendarChange: (blocks: CalendarDraft[]) => void;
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
			{help !== undefined && (
				<p id={`${id}-help`} className="text-muted text-xs">
					{help}
				</p>
			)}
			{error !== undefined && (
				<p id={`${id}-error`} className="text-bad text-xs">
					{error}
				</p>
			)}
		</div>
	);
}

export const EXCLUDED_TAGS_HELP = "Days carrying a checked tag do not count toward the HRV, sleep and readiness baselines";

function ExcludedTagsField({ value, error, onChange }: { value: string; error: string | undefined; onChange: (id: string, value: string) => void }) {
	const checked = DAY_TAGS.filter((tag) => value.split(",").includes(tag));
	const describedBy = [`${EXCLUDED_TAGS_ID}-help`, error === undefined ? null : `${EXCLUDED_TAGS_ID}-error`].filter((part) => part !== null).join(" ");
	return (
		<fieldset aria-describedby={describedBy}>
			<legend className="text-muted mb-2 text-sm font-medium">Leave out of the baseline</legend>
			<p id={`${EXCLUDED_TAGS_ID}-help`} className="text-muted mb-1 text-xs">
				{EXCLUDED_TAGS_HELP}
			</p>
			<div className="flex flex-wrap gap-x-4">
				{DAY_TAGS.map((tag) => (
					<label key={tag} className="text-secondary inline-flex min-h-11 items-center gap-2 text-sm">
						<input type="checkbox" className="accent-[var(--brand)]" checked={checked.includes(tag)} onChange={() => onChange(EXCLUDED_TAGS_ID, toggleTag(checked, tag).join(","))} />
						{dayTagLabel(tag)}
					</label>
				))}
			</div>
			{error !== undefined && (
				<p id={`${EXCLUDED_TAGS_ID}-error`} className="text-bad text-xs">
					{error}
				</p>
			)}
		</fieldset>
	);
}

/** The settings form: throttle thresholds, run-classification rules, long-run routes and personal targets, saved from the sticky bar; the outcome of a save is the last line. */
export function SettingsFormView({ values, rules, routes, strength, calendar, errors, saved, rulesChanged, onChange, onRulesChange, onRoutesChange, onStrengthChange, onCalendarChange, onSubmit }: SettingsFormViewProps) {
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
						<div className="grid items-start gap-4 sm:grid-cols-2 lg:grid-cols-4">
							{group.fields.map((field) => {
								const id = throttlePath(field.key);
								return <NumberField key={id} id={id} label={field.label} kind={field.kind} value={values[id]} error={errors[id]} help={field.help} onChange={onChange} />;
							})}
						</div>
					</div>
				))}
				<ExcludedTagsField value={values[EXCLUDED_TAGS_ID]} error={errors[EXCLUDED_TAGS_ID]} onChange={onChange} />
			</SettingsCard>
			<SettingsCard as="fieldset" title="Personal targets">
				<div className="grid items-start gap-4 sm:grid-cols-3">
					{targetFields.map((field) => {
						const id = targetPath(field.key);
						return <NumberField key={id} id={id} label={field.label} kind="decimal" value={values[id]} error={errors[id]} onChange={onChange} />;
					})}
				</div>
			</SettingsCard>
			<SettingsCard as="fieldset" title="Weekly template">
				<div className="grid items-start gap-4 sm:grid-cols-2 lg:grid-cols-4">
					{weeklyTemplateFields.map((field) => {
						const id = targetPath(field.key);
						return <NumberField key={id} id={id} label={field.label} kind="int" value={values[id]} error={errors[id]} help={field.help} onChange={onChange} />;
					})}
				</div>
			</SettingsCard>
			<SettingsCard as="fieldset" title="Cadence lock">
				<div className="grid items-start gap-4 sm:grid-cols-2">
					{cadenceLockFields.map((field) => {
						const id = cadenceLockPath(field.key);
						return <NumberField key={id} id={id} label={field.label} kind="int" value={values[id]} error={errors[id]} help={field.help} onChange={onChange} />;
					})}
				</div>
			</SettingsCard>
			<SettingsCard as="fieldset" title="Planned Z2">
				<div className="grid items-start gap-4 sm:grid-cols-2">
					{z2ComplianceFields.map((field) => {
						const id = z2Path(field.key);
						return <NumberField key={id} id={id} label={field.label} kind={field.kind} value={values[id]} error={errors[id]} help={field.help} onChange={onChange} />;
					})}
				</div>
			</SettingsCard>
			<RunRulesEditorView rules={rules} errors={errors} onChange={onRulesChange} />
			<RoutesEditorView routes={routes} errors={errors} onChange={onRoutesChange} />
			<StrengthEditorView exercises={strength} errors={errors} onChange={onStrengthChange} />
			<TrainingCalendarEditorView blocks={calendar} errors={errors} onChange={onCalendarChange} />
			{saved && (
				<div className="flex flex-wrap items-center gap-4">
					<p role="status" className="text-good inline-flex items-center gap-1 text-sm">
						<Check aria-hidden className="size-4" />
						Settings saved
					</p>
					{rulesChanged && <p className="text-muted text-sm">Activities reprocessed with the new rules</p>}
				</div>
			)}
		</form>
	);
}
