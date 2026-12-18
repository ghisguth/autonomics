import { ArrowDown, ArrowUp, Pencil, Plus, Trash2 } from "lucide-react";
import { useState } from "react";
import type { FieldErrors } from "./form";
import { moveRule } from "./rules";
import { blankRoute, routeInputId, routePath, type RouteDraft, type RouteField } from "./routes";
import { SettingsCard } from "./SettingsCard";

export interface RoutesEditorViewProps {
	routes: readonly RouteDraft[];
	errors: FieldErrors;
	onChange: (routes: RouteDraft[]) => void;
}

const control = "bg-surface h-11 rounded-md border px-3 text-sm";
const iconButton = "border-hairline-strong bg-surface text-secondary inline-flex min-h-11 min-w-11 items-center justify-center rounded-md border disabled:cursor-not-allowed disabled:opacity-50";

/** The collapsed row's one line: the pattern and the climb band, or their absence. */
function routeSummary(route: RouteDraft): string {
	const parts = [route.namePattern.trim() === "" ? "any name" : route.namePattern.trim()];
	const low = route.minElevationGainM.trim();
	const high = route.maxElevationGainM.trim();
	if (low === "" && high === "") {
		parts.push("any climb");
	} else if (high === "") {
		parts.push(`≥ ${low} m`);
	} else if (low === "") {
		parts.push(`≤ ${high} m`);
	} else {
		parts.push(`${low}–${high} m`);
	}

	return parts.join(" · ");
}

/** The long-run routes: a long run joins the first route whose name pattern matches its Garmin name and whose climb band fits its total elevation gain; only the route name is ever shown. */
export function RoutesEditorView({ routes, errors, onChange }: RoutesEditorViewProps) {
	// Which routes the user opened, kept in step with every move, removal and addition so it follows the route, not the index.
	const [opened, setOpened] = useState<boolean[]>([]);
	const flags = routes.map((_, index) => opened[index] ?? false);
	const update = (index: number, field: RouteField, value: string) => onChange(routes.map((route, at) => (at === index ? { ...route, [field]: value } : route)));
	const hasError = (index: number) => Object.keys(errors).some((key) => key.startsWith(`runClassification.routes[${index}].`));

	const toggle = (index: number) => setOpened(flags.map((flag, at) => (at === index ? !flag : flag)));
	const move = (index: number, offset: -1 | 1) => {
		setOpened(moveRule(flags, index, offset));
		onChange(moveRule(routes, index, offset));
	};
	const remove = (index: number) => {
		setOpened(flags.filter((_, at) => at !== index));
		onChange(routes.filter((_, at) => at !== index));
	};
	const add = () => {
		setOpened([...flags, true]);
		onChange([...routes, blankRoute()]);
	};

	const field = (index: number, name: RouteField, label: string, type: "text" | "number", extra?: { placeholder?: string; help?: string }) => {
		const id = routeInputId(index, name);
		const error = errors[routePath(index, name)];
		const describedBy = [extra?.help === undefined ? null : `${id}-help`, error === undefined ? null : `${id}-error`].filter((part) => part !== null).join(" ");
		return (
			<div className="flex flex-col gap-1">
				<label htmlFor={id} className="text-secondary text-sm">
					{label}
					<span className="sr-only"> (route {index + 1})</span>
				</label>
				<input
					id={id}
					type={type}
					step={type === "number" ? "any" : undefined}
					placeholder={extra?.placeholder}
					value={routes[index][name]}
					aria-invalid={error !== undefined}
					aria-describedby={describedBy === "" ? undefined : describedBy}
					onChange={(event) => update(index, name, event.target.value)}
					className={`${control} ${type === "number" ? "tabular-nums" : ""} ${error === undefined ? "border-hairline-strong" : "border-bad"}`}
				/>
				{extra?.help !== undefined && (
					<p id={`${id}-help`} className="text-muted text-xs">
						{extra.help}
					</p>
				)}
				{error !== undefined && (
					<p id={`${id}-error`} className="text-bad text-xs">
						{error}
					</p>
				)}
			</div>
		);
	};

	return (
		<SettingsCard
			as="fieldset"
			title="Long-run routes"
			description="A long run joins the first route whose name pattern matches its Garmin name and whose climb band fits its total elevation gain; the rest stay in one unrouted group. Only the route name is shown, never the Garmin name."
		>
			<ol className="flex flex-col gap-4">
				{routes.map((route, index) => {
					const expanded = flags[index] || hasError(index);
					const fieldsId = `route-${index}-fields`;
					return (
						<li key={index} aria-label={`Route ${index + 1}`} className="border-hairline-strong flex flex-col gap-4 rounded-lg border p-4">
							<div className="flex flex-wrap items-center justify-between gap-2">
								<div className="min-w-0 flex-1 basis-48">
									<h3 className="truncate text-sm font-medium tabular-nums">
										Route {index + 1} · {route.name.trim() === "" ? "unnamed" : route.name}
									</h3>
									<p className="text-muted truncate text-xs">{routeSummary(route)}</p>
								</div>
								<div className="flex gap-2">
									<button type="button" aria-label={`Move route ${index + 1} up`} disabled={index === 0} onClick={() => move(index, -1)} className={iconButton}>
										<ArrowUp aria-hidden className="size-4" />
									</button>
									<button type="button" aria-label={`Move route ${index + 1} down`} disabled={index === routes.length - 1} onClick={() => move(index, 1)} className={iconButton}>
										<ArrowDown aria-hidden className="size-4" />
									</button>
									<button type="button" aria-label={`Edit route ${index + 1}`} aria-expanded={expanded} aria-controls={fieldsId} onClick={() => toggle(index)} className={iconButton}>
										<Pencil aria-hidden className="size-4" />
									</button>
									<button type="button" aria-label={`Remove route ${index + 1}`} onClick={() => remove(index)} className={iconButton}>
										<Trash2 aria-hidden className="size-4" />
									</button>
								</div>
							</div>
							{expanded && (
								<div id={fieldsId} className="grid items-start gap-4 sm:grid-cols-2 lg:grid-cols-4">
									{field(index, "name", "Name", "text", { placeholder: "River bend" })}
									{field(index, "namePattern", "Name pattern", "text", { placeholder: "(?i)\\briver\\b", help: "Regex the Garmin activity name must match; empty matches any name" })}
									{field(index, "minElevationGainM", "Min climb (m)", "number")}
									{field(index, "maxElevationGainM", "Max climb (m)", "number")}
								</div>
							)}
						</li>
					);
				})}
			</ol>
			<button type="button" aria-label="Add route" onClick={add} className={`${iconButton} gap-2 self-start px-4 text-sm`}>
				<Plus aria-hidden className="size-4" />
				Add route
			</button>
		</SettingsCard>
	);
}
