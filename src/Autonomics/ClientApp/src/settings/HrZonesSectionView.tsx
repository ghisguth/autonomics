import { Check, Pencil, Plus, Save, Trash2, X } from "lucide-react";
import { useEffect, useRef, type FormEvent } from "react";
import { HR_ZONE_METHODS, type HrZoneMethod, type HrZoneProfileDto } from "../api/types";
import { OFFLINE_TITLE } from "../offline/useOnlineStatus";
import type { FieldErrors } from "./form";
import { SettingsCard } from "./SettingsCard";
import { floorIds, methodLabels, type HrZoneFieldId, type HrZoneValues } from "./hrZones";

export interface HrZonesSectionViewProps {
	profiles: readonly HrZoneProfileDto[];
	values: HrZoneValues;
	errors: FieldErrors;
	formError: string | null;
	saving: boolean;
	/** Disables Add/Save/Delete/Confirm delete buttons while the server cannot be reached. */
	offline?: boolean;
	/** The `validFrom` of the profile being replaced, or null in Add mode. */
	editing: string | null;
	/** The last save went through and the server reprocessed the activities it covers. */
	saved: boolean;
	/** The `validFrom` whose delete asks for confirmation, or null when no row is confirming. */
	confirmingDelete: string | null;
	/** The `validFrom` whose DELETE request is in flight, or null. */
	deleting: string | null;
	/** The outcome notice under the table after a delete: `done` with the Check icon, `error` as an alert. */
	deleteNotice: DeleteNotice | null;
	onChange: (id: HrZoneFieldId, value: string) => void;
	onSubmit: () => void;
	onEdit: (profile: HrZoneProfileDto) => void;
	onCancel: () => void;
	onAskDelete: (validFrom: string) => void;
	onCancelDelete: () => void;
	onConfirmDelete: (validFrom: string) => void;
}

/** The delete outcome shown under the table: `done` is a status with the Check icon, `error` an alert. */
export type DeleteNotice = { tone: "done" | "error"; text: string };

const control = "bg-surface h-11 rounded-md border px-3 text-sm";
const th = "px-3 py-2 text-right font-medium whitespace-nowrap";
const td = "px-3 py-2 text-right whitespace-nowrap";
const rowButton = "border-hairline-strong bg-surface text-primary inline-flex h-11 items-center gap-2 rounded-md border px-3 text-sm font-medium whitespace-nowrap disabled:cursor-not-allowed disabled:opacity-50";
const confirmButton = "bg-surface text-bad border-bad inline-flex h-11 items-center gap-2 rounded-md border px-3 text-sm font-medium whitespace-nowrap disabled:cursor-not-allowed disabled:opacity-50";
const focusRing = "outline-none focus-visible:outline-2 focus-visible:outline-brand";

/** A numeric column header with the unit as a muted second line, as in the daily table. */
function UnitHeader({ children }: { children: string }) {
	return (
		<th scope="col" className={th}>
			{children} <span className="text-muted block text-xs font-normal">bpm</span>
		</th>
	);
}

interface InputProps {
	id: HrZoneFieldId;
	label: string;
	type: "date" | "number" | "text";
	values: HrZoneValues;
	errors: FieldErrors;
	required?: boolean;
	readOnly?: boolean;
	onChange: (id: HrZoneFieldId, value: string) => void;
}

function Input({ id, label, type, values, errors, required, readOnly, onChange }: InputProps) {
	const error = errors[id];
	return (
		<div className="flex flex-col gap-1">
			<label htmlFor={`hr-${id}`} className="text-secondary text-sm">
				{label}
			</label>
			<input
				id={`hr-${id}`}
				type={type}
				step={type === "number" ? "1" : undefined}
				required={required}
				readOnly={readOnly}
				value={values[id]}
				aria-invalid={error !== undefined}
				aria-describedby={error === undefined ? undefined : `hr-${id}-error`}
				onChange={(event) => {
					if (!readOnly) {
						onChange(id, event.target.value);
					}
				}}
				className={`${control} ${type === "number" ? "tabular-nums" : ""} ${error === undefined ? "border-hairline-strong" : "border-bad"} ${readOnly ? "bg-surface-muted text-muted cursor-not-allowed" : ""}`}
			/>
			{error !== undefined && (
				<p id={`hr-${id}-error`} role="alert" className="text-bad text-xs">
					{error}
				</p>
			)}
		</div>
	);
}

/** The HR zone profile history (newest first) and the form that adds a profile at any free date or replaces one. */
export function HrZonesSectionView({
	profiles,
	values,
	errors,
	formError,
	saving,
	offline = false,
	editing,
	saved,
	confirmingDelete,
	deleting,
	deleteNotice,
	onChange,
	onSubmit,
	onEdit,
	onCancel,
	onAskDelete,
	onCancelDelete,
	onConfirmDelete,
}: HrZonesSectionViewProps) {
	const noticeRef = useRef<HTMLParagraphElement>(null);
	useEffect(() => {
		noticeRef.current?.focus();
	}, [deleteNotice]);
	const submit = (event: FormEvent) => {
		event.preventDefault();
		onSubmit();
	};
	const input = (id: HrZoneFieldId, label: string, type: InputProps["type"], required?: boolean) => (
		<Input id={id} label={label} type={type} values={values} errors={errors} required={required} readOnly={id === "validFrom" && editing !== null} onChange={onChange} />
	);
	const methodError = errors.method;
	const busy = saving || deleting !== null;
	const offlineTitle = offline ? OFFLINE_TITLE : undefined;

	return (
		<SettingsCard as="section" title="Heart rate zones">
			{profiles.length === 0 ? (
				<p className="text-muted text-sm">No profile yet: activities have no HR zones until a profile is added and activities are reprocessed.</p>
			) : (
				<div className="relative overflow-x-auto">
					<table className="w-full text-sm tabular-nums">
						<caption className="sr-only">HR zone profile history, newest first</caption>
						<thead className="text-muted">
							<tr>
								<th scope="col" className={`${th} text-left`}>
									Valid from
								</th>
								<th scope="col" className={`${th} text-left`}>
									Method
								</th>
								<UnitHeader>Max HR</UnitHeader>
								<UnitHeader>Resting HR</UnitHeader>
								{[1, 2, 3, 4, 5].map((zone) => (
									<UnitHeader key={zone}>{`Z${zone}`}</UnitHeader>
								))}
								<th scope="col" className={`${th} text-left`}>
									Note
								</th>
								<th scope="col" className={th}>
									<span className="sr-only">Actions</span>
								</th>
							</tr>
						</thead>
						<tbody>
							{profiles.map((profile) => {
								const confirming = confirmingDelete === profile.validFrom;
								return (
									<tr key={profile.id} className="border-hairline border-t">
										<td className="px-3 py-2 whitespace-nowrap">{profile.validFrom}</td>
										<td className="px-3 py-2">{methodLabels[profile.method]}</td>
										<td className={td}>{profile.maxHrBpm}</td>
										<td className={td}>{profile.restingHrBpm}</td>
										{[profile.z1Floor, profile.z2Floor, profile.z3Floor, profile.z4Floor, profile.z5Floor].map((floor, zone) => (
											<td key={zone} className={td}>
												{floor}
											</td>
										))}
										<td className="px-3 py-2">{profile.note ?? "—"}</td>
										<td className="px-3 py-2 text-right">
											<div className="inline-flex gap-2">
												{confirming ? (
													<button
														key="confirm"
														type="button"
														aria-label={`Confirm delete ${profile.validFrom}`}
														disabled={busy || offline}
														title={offlineTitle}
														onClick={() => onConfirmDelete(profile.validFrom)}
														className={confirmButton}
													>
														<Trash2 aria-hidden className="size-4" />
														{deleting === profile.validFrom ? "Deleting…" : "Confirm delete"}
													</button>
												) : (
													<button key="edit" type="button" aria-label={`Edit ${profile.validFrom}`} disabled={busy} onClick={() => onEdit(profile)} className={rowButton}>
														<Pencil aria-hidden className="size-4" />
														Edit
													</button>
												)}
												<button
													key="toggle"
													type="button"
													aria-label={confirming ? `Cancel deleting ${profile.validFrom}` : `Delete ${profile.validFrom}`}
													disabled={confirming ? busy : busy || offline || editing === profile.validFrom}
													title={confirming ? undefined : offlineTitle}
													onClick={() => (confirming ? onCancelDelete() : onAskDelete(profile.validFrom))}
													className={rowButton}
												>
													{confirming ? <X aria-hidden className="size-4" /> : <Trash2 aria-hidden className="size-4" />}
													{confirming ? "Cancel" : "Delete"}
												</button>
											</div>
										</td>
									</tr>
								);
							})}
						</tbody>
					</table>
				</div>
			)}
			{deleteNotice !== null &&
				(deleteNotice.tone === "done" ? (
					<p ref={noticeRef} tabIndex={-1} role="status" className={`text-good inline-flex items-center gap-1 text-sm ${focusRing}`}>
						<Check aria-hidden className="size-4" />
						{deleteNotice.text}
					</p>
				) : (
					<p ref={noticeRef} tabIndex={-1} role="alert" className={`text-bad text-sm ${focusRing}`}>
						{deleteNotice.text}
					</p>
				))}
			<form noValidate onSubmit={submit} className="flex flex-col gap-4">
				<h3 className="text-muted text-sm font-medium">{editing === null ? "Add a profile" : `Edit the profile valid from ${editing}`}</h3>
				<div className="grid items-end gap-4 sm:grid-cols-2 lg:grid-cols-4">
					{input("validFrom", "Valid from", "date", true)}
					<div className="flex flex-col gap-1">
						<label htmlFor="hr-method" className="text-secondary text-sm">
							Method
						</label>
						<select
							id="hr-method"
							value={values.method}
							aria-invalid={methodError !== undefined}
							aria-describedby={methodError === undefined ? undefined : "hr-method-error"}
							onChange={(event) => onChange("method", event.target.value)}
							className={`${control} ${methodError === undefined ? "border-hairline-strong" : "border-bad"}`}
						>
							{HR_ZONE_METHODS.map((method: HrZoneMethod) => (
								<option key={method} value={method}>
									{methodLabels[method]}
								</option>
							))}
						</select>
						{methodError !== undefined && (
							<p id="hr-method-error" role="alert" className="text-bad text-xs">
								{methodError}
							</p>
						)}
					</div>
					{input("maxHrBpm", "Max HR (bpm)", "number", true)}
					{input("restingHrBpm", "Resting HR (bpm)", "number", true)}
				</div>
				<div className="grid items-end gap-4 sm:grid-cols-3 lg:grid-cols-5">{floorIds.map((id, zone) => input(id, `Z${zone + 1} floor (bpm)`, "number", values.method === "garmin"))}</div>
				<p className="text-muted text-xs">Floors are required for Garmin zones; otherwise leave all five blank to derive them, or give all five to override.</p>
				{input("note", "Note", "text")}
				<div className="flex flex-wrap items-center gap-4">
					<button
						type="submit"
						disabled={saving || deleting !== null || offline}
						title={offlineTitle}
						className="bg-brand text-background inline-flex h-11 items-center gap-2 rounded-md px-4 text-sm font-medium disabled:cursor-not-allowed disabled:opacity-50"
					>
						{editing === null ? <Plus aria-hidden className="size-4" /> : <Save aria-hidden className="size-4" />}
						{saving ? (editing === null ? "Adding…" : "Saving…") : editing === null ? "Add profile" : "Save changes"}
					</button>
					{editing !== null && (
						<button type="button" onClick={onCancel} className="border-hairline-strong bg-surface text-primary inline-flex h-11 items-center rounded-md border px-4 text-sm font-medium">
							Cancel
						</button>
					)}
					{saved && (
						<p role="status" className="text-good inline-flex items-center gap-1 text-sm">
							<Check aria-hidden className="size-4" />
							Profile saved; activities reprocessed
						</p>
					)}
					{formError !== null && (
						<p role="alert" className="text-bad text-sm">
							{formError}
						</p>
					)}
				</div>
			</form>
		</SettingsCard>
	);
}
