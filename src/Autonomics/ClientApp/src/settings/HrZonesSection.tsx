import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError, appendHrZoneProfile, deleteHrZoneProfile, describeError, REPROCESS_INTEGRITY_PROBLEM, replaceHrZoneProfile } from "../api/client";
import type { HrZoneProfileDto, NewHrZoneProfile } from "../api/types";
import { hrZonesQuery, invalidateActivityQueries, queryKeys } from "../api/queries";
import { useOnlineStatus } from "../offline/useOnlineStatus";
import type { FieldErrors } from "./form";
import { emptyHrZoneValues, splitHrZoneProblem, toNewProfile, toValues, type HrZoneFieldId, type HrZoneValues } from "./hrZones";
import { HrZonesSectionView, type DeleteNotice } from "./HrZonesSectionView";
import { integrityText, refreshStoredWrite, storedWriteFailedText } from "./integrity";

interface Save {
	profile: NewHrZoneProfile;
	/** The `validFrom` being replaced, or null to add. */
	editing: string | null;
}

/** Loads the zone profile history, adds a profile at any free date, replaces one or deletes one after an inline confirm; the server reprocesses the activities the written or deleted profile covers. */
export function HrZonesSection() {
	const online = useOnlineStatus();
	const queryClient = useQueryClient();
	const profiles = useQuery(hrZonesQuery());
	const [values, setValues] = useState<HrZoneValues>(emptyHrZoneValues);
	const [editing, setEditing] = useState<string | null>(null);
	const [errors, setErrors] = useState<FieldErrors>({});
	const [formError, setFormError] = useState<string | null>(null);
	const [saved, setSaved] = useState(false);
	const [confirmingDelete, setConfirmingDelete] = useState<string | null>(null);
	const [deleteNotice, setDeleteNotice] = useState<DeleteNotice | null>(null);

	const refresh = () => Promise.all([queryClient.invalidateQueries({ queryKey: queryKeys.hrZones() }), invalidateActivityQueries(queryClient)]);

	const save = useMutation({
		mutationFn: ({ profile, editing: replacing }: Save) => (replacing === null ? appendHrZoneProfile(profile) : replaceHrZoneProfile(replacing, profile)),
		onSuccess: async () => {
			setValues(emptyHrZoneValues);
			setEditing(null);
			setSaved(true);
			await refresh();
		},
		onError: async (error) => {
			if (error instanceof ApiError && error.status === 400 && error.errors !== null) {
				const { fields, others } = splitHrZoneProblem(error);
				setErrors(fields);
				setFormError(others.length === 0 ? null : `Save failed: ${others.join("; ")}`);
			} else if (error instanceof ApiError && error.status === 409) {
				setErrors({ validFrom: describeError(error) });
			} else if (error instanceof ApiError && error.type === REPROCESS_INTEGRITY_PROBLEM) {
				await refreshStoredWrite(queryClient);
				setValues(emptyHrZoneValues);
				setEditing(null);
				setFormError(storedWriteFailedText(error));
			} else {
				setFormError(`Save failed: ${describeError(error)}`);
			}
		},
	});

	const remove = useMutation({
		mutationFn: (validFrom: string) => deleteHrZoneProfile(validFrom),
		onSuccess: async (_result, validFrom) => {
			setConfirmingDelete(null);
			setDeleteNotice({ tone: "done", text: `Profile ${validFrom} deleted; activities reprocessed` });
			await refresh();
		},
		onError: async (error) => {
			setConfirmingDelete(null);
			if (error instanceof ApiError && error.type === REPROCESS_INTEGRITY_PROBLEM) {
				setDeleteNotice({ tone: "error", text: integrityText(error) });
				await refresh();
			} else if (error instanceof ApiError && error.status === 404) {
				setDeleteNotice({ tone: "error", text: `Delete failed: ${describeError(error)}` });
				await queryClient.invalidateQueries({ queryKey: queryKeys.hrZones() });
			} else {
				setDeleteNotice({ tone: "error", text: `Delete failed: ${describeError(error)}` });
			}
		},
	});

	if (profiles.isPending) {
		return <p className="text-muted text-sm">Loading the HR zone profiles…</p>;
	}

	if (profiles.isError) {
		return (
			<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
				HR zone profiles unavailable: {describeError(profiles.error)}
			</p>
		);
	}

	const change = (id: HrZoneFieldId, value: string) => {
		setValues({ ...values, [id]: value });
		setSaved(false);
	};

	const edit = (profile: HrZoneProfileDto) => {
		setValues(toValues(profile));
		setEditing(profile.validFrom);
		setErrors({});
		setFormError(null);
		setSaved(false);
		setConfirmingDelete(null);
		setDeleteNotice(null);
	};

	const cancel = () => {
		setValues(emptyHrZoneValues);
		setEditing(null);
		setErrors({});
		setFormError(null);
	};

	const submit = () => {
		setSaved(false);
		setFormError(null);
		setConfirmingDelete(null);
		setDeleteNotice(null);
		const request = toNewProfile(values);
		if ("errors" in request) {
			setErrors(request.errors);
			return;
		}

		setErrors({});
		save.mutate({ profile: request.profile, editing });
	};

	return (
		<HrZonesSectionView
			profiles={profiles.data}
			values={values}
			errors={errors}
			formError={formError}
			saving={save.isPending}
			offline={!online}
			editing={editing}
			saved={saved}
			confirmingDelete={confirmingDelete}
			deleting={remove.isPending ? (remove.variables ?? null) : null}
			deleteNotice={deleteNotice}
			onChange={change}
			onSubmit={submit}
			onEdit={edit}
			onCancel={cancel}
			onAskDelete={(validFrom) => {
				setConfirmingDelete(validFrom);
				setDeleteNotice(null);
				setSaved(false);
			}}
			onCancelDelete={() => setConfirmingDelete(null)}
			onConfirmDelete={(validFrom) => remove.mutate(validFrom)}
		/>
	);
}
