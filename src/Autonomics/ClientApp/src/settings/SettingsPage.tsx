import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import type { SettingsDto } from "../api/types";
import { ApiError, describeError, saveSettings } from "../api/client";
import { queryKeys, settingsQuery } from "../api/queries";
import type { FieldErrors, FormValues } from "./form";
import { isPristine, splitProblem, toRequest, toValues } from "./form";
import { SettingsFormView } from "./SettingsFormView";

/** `/settings`: loads the settings, keeps the draft, and saves throttle and targets with one PUT. */
export function SettingsPage() {
	const queryClient = useQueryClient();
	const settings = useQuery(settingsQuery());
	const [draft, setDraft] = useState<FormValues | null>(null);
	const [errors, setErrors] = useState<FieldErrors>({});
	const [formError, setFormError] = useState<string | null>(null);
	const [saved, setSaved] = useState(false);

	const save = useMutation({
		mutationFn: (settings: SettingsDto) => saveSettings(settings),
		onSuccess: async (stored) => {
			queryClient.setQueryData(queryKeys.settings(), stored);
			setDraft(null);
			setSaved(true);
			await queryClient.invalidateQueries({ queryKey: queryKeys.throttle() });
		},
		onError: (error) => {
			if (error instanceof ApiError && error.status === 400 && error.errors !== null) {
				const { fields, others } = splitProblem(error);
				setErrors(fields);
				setFormError(others.length === 0 ? null : `Save failed: ${others.join("; ")}`);
			} else {
				setFormError(`Save failed: ${describeError(error)}`);
			}
		},
	});

	const heading = <h1 className="text-2xl font-semibold">Settings</h1>;
	if (settings.isPending) {
		return (
			<section className="flex flex-col gap-6">
				{heading}
				<p className="text-muted text-sm">Loading the settings…</p>
			</section>
		);
	}

	if (settings.isError) {
		return (
			<section className="flex flex-col gap-6">
				{heading}
				<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
					Settings unavailable: {describeError(settings.error)}
				</p>
			</section>
		);
	}

	const loaded = settings.data;
	const values = draft ?? toValues(loaded);

	const change = (id: string, value: string) => {
		setDraft({ ...values, [id]: value });
		setSaved(false);
	};

	const submit = () => {
		setSaved(false);
		setFormError(null);
		const request = toRequest(loaded, values);
		if ("errors" in request) {
			setErrors(request.errors);
			return;
		}

		setErrors({});
		save.mutate(request.settings);
	};

	return (
		<section className="flex flex-col gap-6">
			{heading}
			<SettingsFormView values={values} errors={errors} formError={formError} saving={save.isPending} saved={saved} pristine={isPristine(values, loaded)} onChange={change} onSubmit={submit} />
		</section>
	);
}
