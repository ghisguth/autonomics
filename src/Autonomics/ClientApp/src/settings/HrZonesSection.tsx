import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ApiError, appendHrZoneProfile, describeError } from "../api/client";
import type { NewHrZoneProfile } from "../api/types";
import { hrZonesQuery, queryKeys } from "../api/queries";
import type { FieldErrors } from "./form";
import { emptyHrZoneValues, splitHrZoneProblem, toNewProfile, type HrZoneFieldId, type HrZoneValues } from "./hrZones";
import { HrZonesSectionView } from "./HrZonesSectionView";

/** Loads the zone profile history and appends to it; the history is never edited. */
export function HrZonesSection() {
	const queryClient = useQueryClient();
	const profiles = useQuery(hrZonesQuery());
	const [values, setValues] = useState<HrZoneValues>(emptyHrZoneValues);
	const [errors, setErrors] = useState<FieldErrors>({});
	const [formError, setFormError] = useState<string | null>(null);
	const [added, setAdded] = useState(false);

	const append = useMutation({
		mutationFn: (profile: NewHrZoneProfile) => appendHrZoneProfile(profile),
		onSuccess: async () => {
			setValues(emptyHrZoneValues);
			setAdded(true);
			await queryClient.invalidateQueries({ queryKey: queryKeys.hrZones() });
		},
		onError: (error) => {
			if (error instanceof ApiError && error.status === 400 && error.errors !== null) {
				const { fields, others } = splitHrZoneProblem(error);
				setErrors(fields);
				setFormError(others.length === 0 ? null : `Add failed: ${others.join("; ")}`);
			} else if (error instanceof ApiError && error.status === 409) {
				setErrors({ validFrom: describeError(error) });
			} else {
				setFormError(`Add failed: ${describeError(error)}`);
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
		setAdded(false);
	};

	const submit = () => {
		setAdded(false);
		setFormError(null);
		const request = toNewProfile(values);
		if ("errors" in request) {
			setErrors(request.errors);
			return;
		}

		setErrors({});
		append.mutate(request.profile);
	};

	return <HrZonesSectionView profiles={profiles.data} values={values} errors={errors} formError={formError} saving={append.isPending} added={added} onChange={change} onSubmit={submit} />;
}
