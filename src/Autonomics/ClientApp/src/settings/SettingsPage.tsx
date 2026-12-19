import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import type { SettingsDto } from "../api/types";
import { ApiError, describeError, REPROCESS_INTEGRITY_PROBLEM, saveSettings } from "../api/client";
import { invalidateActivityQueries, queryKeys, settingsQuery } from "../api/queries";
import { cadenceLockFields, cadenceLockPath } from "./fields";
import type { FieldErrors, FormValues } from "./form";
import { isPristine, splitProblem, toRequest, toValues } from "./form";
import { HrZonesSection } from "./HrZonesSection";
import { refreshStoredWrite, storedWriteFailedText } from "./integrity";
import { ReprocessSection } from "./ReprocessSection";
import { routesPristine, toRouteDrafts, toRoutes, type RouteDraft } from "./routes";
import { rulesPristine, toRuleDrafts, toRules, type RuleDraft } from "./rules";
import { strengthPristine, toStrengthDrafts, toStrengthExercises, type StrengthDraft } from "./strength";
import { calendarPristine, toCalendarBlocks, toCalendarDrafts, type CalendarDraft } from "./trainingCalendar";
import { ServiceInfo } from "../shell/ServiceInfo";
import { useOnlineStatus } from "../offline/useOnlineStatus";
import { SaveBar } from "./SaveBar";
import { SETTINGS_FORM_ID, SettingsFormView } from "./SettingsFormView";

interface SaveRequest {
	settings: SettingsDto;
	/** The rules differed from the stored ones, so the server reprocessed the activities during the save. */
	rulesChanged: boolean;
}

/** `/settings`: loads the settings, keeps the draft, and saves throttle, targets, the run rules and the long-run routes with one PUT. */
export function SettingsPage() {
	const online = useOnlineStatus();
	const queryClient = useQueryClient();
	const settings = useQuery(settingsQuery());
	const [draft, setDraft] = useState<FormValues | null>(null);
	const [rulesDraft, setRulesDraft] = useState<RuleDraft[] | null>(null);
	const [routesDraft, setRoutesDraft] = useState<RouteDraft[] | null>(null);
	const [strengthDraft, setStrengthDraft] = useState<StrengthDraft[] | null>(null);
	const [calendarDraft, setCalendarDraft] = useState<CalendarDraft[] | null>(null);
	const [errors, setErrors] = useState<FieldErrors>({});
	const [formError, setFormError] = useState<string | null>(null);
	const [saved, setSaved] = useState(false);
	const [rulesChanged, setRulesChanged] = useState(false);
	const [discards, setDiscards] = useState(0);

	const save = useMutation({
		mutationFn: ({ settings }: SaveRequest) => saveSettings(settings),
		onSuccess: async (stored, { rulesChanged: changed }) => {
			queryClient.setQueryData(queryKeys.settings(), stored);
			setDraft(null);
			setRulesDraft(null);
			setRoutesDraft(null);
			setStrengthDraft(null);
			setCalendarDraft(null);
			setSaved(true);
			setRulesChanged(changed);
			await queryClient.invalidateQueries({ queryKey: queryKeys.throttle() });
			await queryClient.invalidateQueries({ queryKey: queryKeys.bodyGoals() });

			// The block calendar is graded on read too: the Summary's block card just changed.
			await queryClient.invalidateQueries({ queryKey: ["summary"] });

			// The planned-Z2 ceilings are graded on read: no reprocess ran, but the Runs page's flags and deltas just changed.
			await queryClient.invalidateQueries({ queryKey: ["runs"] });

			// The weekly template is graded on read too: the strength compliance and the weekly rollup's template column just changed.
			await queryClient.invalidateQueries({ queryKey: ["strength"] });
			await queryClient.invalidateQueries({ queryKey: ["weekly"] });
			if (changed) {
				await invalidateActivityQueries(queryClient);
			}
		},
		onError: async (error) => {
			if (error instanceof ApiError && error.status === 400 && error.errors !== null) {
				const { fields, others } = splitProblem(error, rules.length, routes.length, strengthExercises.length, blocks.length);
				setErrors(fields);
				setFormError(others.length === 0 ? null : `Save failed: ${others.join("; ")}`);
			} else if (error instanceof ApiError && error.type === REPROCESS_INTEGRITY_PROBLEM) {
				await refreshStoredWrite(queryClient);
				setDraft(null);
				setRulesDraft(null);
				setRoutesDraft(null);
				setStrengthDraft(null);
				setCalendarDraft(null);
				setFormError(storedWriteFailedText(error));
			} else {
				setFormError(`Save failed: ${describeError(error)}`);
			}
		},
	});

	const heading = <h1 className="sr-only">Settings</h1>;
	if (settings.isPending) {
		return (
			<section className="flex flex-col gap-6">
				{heading}
				<p className="text-muted text-sm">Loading the settings…</p>
				<ServiceInfo />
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
				<ServiceInfo />
			</section>
		);
	}

	const loaded = settings.data;
	const values = draft ?? toValues(loaded);
	const rules = rulesDraft ?? toRuleDrafts(loaded.runClassification.rules);
	const routes = routesDraft ?? toRouteDrafts(loaded.runClassification.routes);
	const strengthExercises = strengthDraft ?? toStrengthDrafts(loaded.strength.exercises);
	const blocks = calendarDraft ?? toCalendarDrafts(loaded.trainingCalendar.blocks);

	const change = (id: string, value: string) => {
		setDraft({ ...values, [id]: value });
		setSaved(false);
	};

	const changeRules = (next: RuleDraft[]) => {
		setRulesDraft(next);
		setSaved(false);
	};

	const changeRoutes = (next: RouteDraft[]) => {
		setRoutesDraft(next);
		setSaved(false);
	};

	const changeStrength = (next: StrengthDraft[]) => {
		setStrengthDraft(next);
		setSaved(false);
	};

	const changeCalendar = (next: CalendarDraft[]) => {
		setCalendarDraft(next);
		setSaved(false);
	};

	const pristine =
		isPristine(values, loaded) &&
		rulesPristine(rules, loaded.runClassification.rules) &&
		routesPristine(routes, loaded.runClassification.routes) &&
		strengthPristine(strengthExercises, loaded.strength.exercises) &&
		calendarPristine(blocks, loaded.trainingCalendar.blocks);

	const discard = () => {
		setDraft(null);
		setRulesDraft(null);
		setRoutesDraft(null);
		setStrengthDraft(null);
		setCalendarDraft(null);
		setErrors({});
		setFormError(null);
		setDiscards(discards + 1);
	};

	const submit = () => {
		setSaved(false);
		setFormError(null);
		const request = toRequest(loaded, values);
		const parsedRules = toRules(rules);
		const parsedRoutes = toRoutes(routes);
		const parsedStrength = toStrengthExercises(strengthExercises);
		const parsedCalendar = toCalendarBlocks(blocks);
		if ("errors" in request || "errors" in parsedRules || "errors" in parsedRoutes || "errors" in parsedStrength || "errors" in parsedCalendar) {
			setErrors({
				...("errors" in request ? request.errors : {}),
				...("errors" in parsedRules ? parsedRules.errors : {}),
				...("errors" in parsedRoutes ? parsedRoutes.errors : {}),
				...("errors" in parsedStrength ? parsedStrength.errors : {}),
				...("errors" in parsedCalendar ? parsedCalendar.errors : {}),
			});
			return;
		}

		// The routes are matched on read: saving them never reprocesses the activities, whatever changed.
		const thresholdsChanged = cadenceLockFields.some((field) => values[cadenceLockPath(field.key)] !== String(loaded.runClassification[field.key]));
		setErrors({});
		save.mutate({
			settings: {
				...request.settings,
				runClassification: { ...request.settings.runClassification, rules: parsedRules.rules, routes: parsedRoutes.routes },
				strength: { exercises: parsedStrength.exercises },
				trainingCalendar: { blocks: parsedCalendar.blocks },
			},
			rulesChanged: thresholdsChanged || !rulesPristine(rules, loaded.runClassification.rules),
		});
	};

	return (
		<section className="flex flex-col gap-6">
			{heading}
			<SettingsFormView
				key={discards}
				values={values}
				rules={rules}
				routes={routes}
				strength={strengthExercises}
				calendar={blocks}
				errors={errors}
				saved={saved}
				rulesChanged={rulesChanged}
				onChange={change}
				onRulesChange={changeRules}
				onRoutesChange={changeRoutes}
				onStrengthChange={changeStrength}
				onCalendarChange={changeCalendar}
				onSubmit={submit}
			/>
			{formError !== null && pristine && (
				<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
					{formError}
				</p>
			)}
			<HrZonesSection />
			<ReprocessSection />
			<ServiceInfo />
			{(!pristine || save.isPending) && <SaveBar saving={save.isPending} offline={!online} error={formError} formId={SETTINGS_FORM_ID} onDiscard={discard} />}
		</section>
	);
}
