import { useQuery } from "@tanstack/react-query";
import { Link, useSearchParams } from "react-router";
import { describeError } from "../api/client";
import { bodyGoalQuery, bodyLastQuery, bodyQuery, settingsQuery } from "../api/queries";
import { inlineLink } from "../components/linkStyles";
import { addDays, withCustomRange } from "../dateRange/range";
import { useDateRange } from "../dateRange/useDateRange";
import { formatLocalDay } from "../format/time";
import { FitIndexUpload } from "../shell/FitIndexUpload";
import { BodyView } from "./BodyView";
import { bodyFamilyFor, type BodyTargets } from "./bodyFamilies";

const DAY_MS = 86_400_000;

function daySpan(from: string, to: string): number {
	return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / DAY_MS) + 1;
}

/** The weight band and lean-mass floor of the settings when each is a finite number, else `null` (loading, failed, or not the settings): never a guessed value. */
function targetsOf(settings: unknown): BodyTargets {
	const targets = (settings as { targets?: Record<string, unknown> } | undefined)?.targets;
	const number = (key: keyof BodyTargets) => {
		const value = targets?.[key];
		return typeof value === "number" && Number.isFinite(value) ? value : null;
	};

	return { weightMinKg: number("weightMinKg"), weightMaxKg: number("weightMaxKg"), leanMassFloorKg: number("leanMassFloorKg") };
}

/** The scale and tape readings for the date range and `family` in the URL; one fetch serves both tabs. */
export function BodyPage() {
	const { from, to } = useDateRange();
	const [params, setParams] = useSearchParams();
	const family = bodyFamilyFor(params.get("family"));
	const body = useQuery(bodyQuery(from, to));
	const settings = useQuery({ ...settingsQuery(), enabled: family.kind === "scale" });
	const goal = useQuery({ ...bodyGoalQuery(to), enabled: family.kind === "scale" });
	const rangeEmpty = body.data !== undefined && !body.data.some((reading) => reading.kind === family.kind);
	const lastReading = useQuery({ ...bodyLastQuery(family.kind), enabled: rangeEmpty });
	const last = lastReading.data?.date ?? undefined;

	return (
		<section className="flex flex-col gap-6">
			<h1 className="sr-only">Body</h1>
			{body.error ? (
				<p role="alert" className="border-hairline bg-surface text-bad rounded-lg border p-4 text-sm">
					Body measurements unavailable: {describeError(body.error)}
				</p>
			) : body.data === undefined ? (
				<p className="text-muted text-sm">Loading the body measurements…</p>
			) : (
				<BodyView
					family={family.id}
					onFamilyChange={(id) =>
						setParams((previous) => {
							const next = new URLSearchParams(previous);
							next.set("family", id);
							return next;
						})
					}
					readings={body.data}
					targets={targetsOf(settings.data)}
					goal={goal.data}
					goalError={goal.error}
					emptyNotice={lastReading.data === undefined && !lastReading.isError ? undefined : <EmptyNotice last={last} known={lastReading.data !== undefined} from={from} to={to} params={params} />}
				/>
			)}
		</section>
	);
}

interface EmptyNoticeProps {
	last: string | undefined;
	/** False when the last-reading request failed: the notice then says nothing about the past. */
	known: boolean;
	from: string;
	to: string;
	params: URLSearchParams;
}

/** What an empty range says: the last reading wherever it falls, with a link to the same-length range ending then, and the upload. */
function EmptyNotice({ last, known, from, to, params }: EmptyNoticeProps) {
	const search = last === undefined ? "" : withCustomRange(params, addDays(last, 1 - daySpan(from, to)), last).toString();

	return (
		<div className="border-hairline bg-surface flex flex-wrap items-center gap-3 rounded-lg border p-4 text-sm">
			<p>
				{last === undefined ? (known ? "No readings yet. Upload a FitIndex CSV with the upload button, here or in the header." : "No readings in this range.") : `No readings in this range. Last reading ${formatLocalDay(last)}.`}
				{last !== undefined && (
					<>
						{" "}
						<Link to={{ search }} className={inlineLink}>
							Show it
						</Link>
					</>
				)}
			</p>
			<FitIndexUpload />
		</div>
	);
}
