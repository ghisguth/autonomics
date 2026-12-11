import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError, appendHrZoneProfile, describeError, replaceHrZoneProfile, type ReprocessRange } from "../api/client";
import type { HrZoneProfileDto, NewHrZoneProfile } from "../api/types";
import { hrZonesQuery, queryKeys } from "../api/queries";
import type { FieldErrors } from "./form";
import { affectedRange, emptyHrZoneValues, splitHrZoneProblem, toNewProfile, toValues, type HrZoneFieldId, type HrZoneValues } from "./hrZones";
import { HrZonesSectionView } from "./HrZonesSectionView";
import { useReprocessActivities } from "./useReprocessActivities";

interface Save {
	profile: NewHrZoneProfile;
	/** The `validFrom` being replaced, or null to add. */
	editing: string | null;
	range: ReprocessRange;
}

/** Loads the zone profile history, adds a profile at any free date or replaces one, then reprocesses exactly the dates the change affects. */
export function HrZonesSection() {
	const queryClient = useQueryClient();
	const profiles = useQuery(hrZonesQuery());
	const [values, setValues] = useState<HrZoneValues>(emptyHrZoneValues);
	const [editing, setEditing] = useState<string | null>(null);
	const [errors, setErrors] = useState<FieldErrors>({});
	const [formError, setFormError] = useState<string | null>(null);
	const reprocess = useReprocessActivities();

	const save = useMutation({
		mutationFn: ({ profile, editing: replacing }: Save) => (replacing === null ? appendHrZoneProfile(profile) : replaceHrZoneProfile(replacing, profile)),
		onSuccess: (_saved, { range }) => {
			setValues(emptyHrZoneValues);
			setEditing(null);
			void queryClient.invalidateQueries({ queryKey: queryKeys.hrZones() });
			reprocess.run(range);
		},
		onError: (error) => {
			if (error instanceof ApiError && error.status === 400 && error.errors !== null) {
				const { fields, others } = splitHrZoneProblem(error);
				setErrors(fields);
				setFormError(others.length === 0 ? null : `Save failed: ${others.join("; ")}`);
			} else if (error instanceof ApiError && error.status === 409) {
				setErrors({ validFrom: describeError(error) });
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
	};

	const edit = (profile: HrZoneProfileDto) => {
		setValues(toValues(profile));
		setEditing(profile.validFrom);
		setErrors({});
		setFormError(null);
	};

	const cancel = () => {
		setValues(emptyHrZoneValues);
		setEditing(null);
		setErrors({});
		setFormError(null);
	};

	const submit = () => {
		reprocess.clear();
		setFormError(null);
		const request = toNewProfile(values);
		if ("errors" in request) {
			setErrors(request.errors);
			return;
		}

		setErrors({});
		save.mutate({ profile: request.profile, editing, range: affectedRange(profiles.data, request.profile.validFrom) });
	};

	return (
		<HrZonesSectionView
			profiles={profiles.data}
			values={values}
			errors={errors}
			formError={formError}
			saving={save.isPending}
			editing={editing}
			reprocessing={reprocess.running}
			reprocessed={reprocess.outcome}
			reprocessFailure={reprocess.failure}
			onChange={change}
			onSubmit={submit}
			onEdit={edit}
			onCancel={cancel}
			onRetry={reprocess.retry}
		/>
	);
}
