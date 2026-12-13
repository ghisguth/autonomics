import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError, appendHrZoneProfile, describeError, REPROCESS_INTEGRITY_PROBLEM, replaceHrZoneProfile } from "../api/client";
import type { HrZoneProfileDto, NewHrZoneProfile } from "../api/types";
import { activityResources, hrZonesQuery, queryKeys } from "../api/queries";
import type { FieldErrors } from "./form";
import { emptyHrZoneValues, splitHrZoneProblem, toNewProfile, toValues, type HrZoneFieldId, type HrZoneValues } from "./hrZones";
import { HrZonesSectionView } from "./HrZonesSectionView";

interface Save {
	profile: NewHrZoneProfile;
	/** The `validFrom` being replaced, or null to add. */
	editing: string | null;
}

/** Loads the zone profile history and adds a profile at any free date or replaces one; the server reprocesses the activities the profile covers during the save. */
export function HrZonesSection() {
	const queryClient = useQueryClient();
	const profiles = useQuery(hrZonesQuery());
	const [values, setValues] = useState<HrZoneValues>(emptyHrZoneValues);
	const [editing, setEditing] = useState<string | null>(null);
	const [errors, setErrors] = useState<FieldErrors>({});
	const [formError, setFormError] = useState<string | null>(null);
	const [saved, setSaved] = useState(false);

	const save = useMutation({
		mutationFn: ({ profile, editing: replacing }: Save) => (replacing === null ? appendHrZoneProfile(profile) : replaceHrZoneProfile(replacing, profile)),
		onSuccess: async () => {
			setValues(emptyHrZoneValues);
			setEditing(null);
			setSaved(true);
			await Promise.all([queryClient.invalidateQueries({ queryKey: queryKeys.hrZones() }), ...activityResources.map((resource) => queryClient.invalidateQueries({ queryKey: [resource] }))]);
		},
		onError: (error) => {
			if (error instanceof ApiError && error.status === 400 && error.errors !== null) {
				const { fields, others } = splitHrZoneProblem(error);
				setErrors(fields);
				setFormError(others.length === 0 ? null : `Save failed: ${others.join("; ")}`);
			} else if (error instanceof ApiError && error.status === 409) {
				setErrors({ validFrom: describeError(error) });
			} else if (error instanceof ApiError && error.type === REPROCESS_INTEGRITY_PROBLEM) {
				const title = error.title ?? `HTTP ${error.status}`;
				setFormError(error.detail === null ? title : `${title}: ${error.detail}`);
			} else {
				setFormError(`Save failed: ${describeError(error)}`);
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
		const request = toNewProfile(values);
		if ("errors" in request) {
			setErrors(request.errors);
			return;
		}

		setErrors({});
		save.mutate({ profile: request.profile, editing });
	};

	return <HrZonesSectionView profiles={profiles.data} values={values} errors={errors} formError={formError} saving={save.isPending} editing={editing} saved={saved} onChange={change} onSubmit={submit} onEdit={edit} onCancel={cancel} />;
}
