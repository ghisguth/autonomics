import type { ReactNode } from "react";
import type { HypothesisDto, HypothesisLagDto, HypothesesResponse } from "../api/types";
import { StatusChip } from "../components/StatusChip";
import { Value } from "../components/Value";
import { formatPValue, formatSigned } from "../format/number";
import { formatDayYear } from "../format/time";
import { ZEBRA_ABOVE_WEEKS } from "../summary/WeeklyRollupsView";
import { lagText, statementFor, verdictLabels } from "./labels";

const notEnough = "Not enough data for this test";
const signedR = (value: number) => formatSigned(value, 3);
const headings = ["Test", "Lag", "n", "n_eff", "r", "p", "p (BH)", "Verdict"];
const scanHeadings = ["Lag", "n", "n_eff", "r", "p"];

/** The 14 hypothesis tests as the API computed them: a header line, the table at `sm:` and up, cards below, the H4 lag scan behind a prop. */
export function HypothesesView({ data, h4Open, onToggleH4 }: { data: HypothesesResponse; h4Open: boolean; onToggleH4: () => void }) {
	return (
		<div className="flex flex-col gap-4">
			<p className="text-secondary text-sm">
				{data.weeks} weeks · {dayOrDash(data.firstWeek)} · {dayOrDash(data.lastWeek)} · {data.familySize} of {data.tests.length} tests evaluable · BH q = 0.05
			</p>
			<div className="hidden sm:block">
				<div className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
					<table aria-label="Hypothesis tests" className="w-full text-sm">
						<thead>
							<tr>
								{headings.map((heading, index) => (
									<th key={heading} scope="col" className={`bg-surface text-muted px-3 py-2 font-medium whitespace-nowrap ${index === 0 ? "text-left" : "text-right"}`}>
										{heading}
									</th>
								))}
							</tr>
						</thead>
						<tbody>
							{data.tests.map((test) => (
								<TestRow key={test.key} test={test} zebra={data.tests.length > ZEBRA_ABOVE_WEEKS} h4Open={h4Open} onToggleH4={onToggleH4} />
							))}
						</tbody>
					</table>
				</div>
			</div>
			<ul className="flex flex-col gap-4 sm:hidden">
				{data.tests.map((test) => (
					<TestCard key={test.key} test={test} h4Open={h4Open} onToggleH4={onToggleH4} />
				))}
			</ul>
			{h4Open && (
				<div className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
					<LagScanTable rows={data.aerobicHighLagScan} />
				</div>
			)}
		</div>
	);
}

function dayOrDash(day: string | null): string {
	return day === null ? "—" : formatDayYear(day);
}

function Cell({ children }: { children: ReactNode }) {
	return <td className="px-3 py-2 text-right whitespace-nowrap tabular-nums">{children}</td>;
}

function TestRow({ test, zebra, h4Open, onToggleH4 }: { test: HypothesisDto; zebra: boolean; h4Open: boolean; onToggleH4: () => void }) {
	const verdict = verdictLabels[test.verdict];
	return (
		<tr className={`border-hairline border-t ${zebra ? "even:bg-surface-muted" : ""}`}>
			<td className="px-3 py-2 text-left whitespace-nowrap">
				{test.key} <span className="text-muted block text-xs">{statementFor(test.predictor, test.outcome)}</span>
				{test.signAsExpected === false && <span className="text-caution block text-xs">Opposite of expected</span>}
				{test.key === "H4" && <LagToggle h4Open={h4Open} onToggleH4={onToggleH4} />}
			</td>
			<td className="px-3 py-2 text-right whitespace-nowrap">{lagText(test.key, test.lagWeeks)}</td>
			<Cell>{test.n}</Cell>
			<Cell>{test.effectiveN}</Cell>
			<Cell>
				<Value value={test.pearsonR} format={signedR} missing={notEnough} />
			</Cell>
			<Cell>
				<Value value={test.pRaw} format={formatPValue} missing={notEnough} />
			</Cell>
			<Cell>
				<Value value={test.pAdjusted} format={formatPValue} missing={notEnough} />
			</Cell>
			<td className="px-3 py-2 text-right whitespace-nowrap">
				<StatusChip tone={verdict.tone}>{verdict.label}</StatusChip>
			</td>
		</tr>
	);
}

function TestCard({ test, h4Open, onToggleH4 }: { test: HypothesisDto; h4Open: boolean; onToggleH4: () => void }) {
	const verdict = verdictLabels[test.verdict];
	return (
		<li className="border-hairline bg-surface rounded-lg border p-4">
			<div className="flex items-start justify-between gap-2">
				<div>
					<p className="font-medium">{test.key}</p>
					<p className="text-muted text-xs">{statementFor(test.predictor, test.outcome)}</p>
					{test.signAsExpected === false && <p className="text-caution text-xs">Opposite of expected</p>}
					{test.key === "H4" && <LagToggle h4Open={h4Open} onToggleH4={onToggleH4} />}
				</div>
				<StatusChip tone={verdict.tone}>{verdict.label}</StatusChip>
			</div>
			<dl className="mt-3 grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
				<Field name="Lag">{lagText(test.key, test.lagWeeks)}</Field>
				<Field name="n">{test.n}</Field>
				<Field name="n_eff">{test.effectiveN}</Field>
				<Field name="r">
					<Value value={test.pearsonR} format={signedR} missing={notEnough} />
				</Field>
				<Field name="p">
					<Value value={test.pRaw} format={formatPValue} missing={notEnough} />
				</Field>
				<Field name="p (BH)">
					<Value value={test.pAdjusted} format={formatPValue} missing={notEnough} />
				</Field>
			</dl>
		</li>
	);
}

function Field({ name, children }: { name: string; children: ReactNode }) {
	return (
		<div className="flex items-baseline justify-between gap-2">
			<dt className="text-muted">{name}</dt>
			<dd className="tabular-nums">{children}</dd>
		</div>
	);
}

function LagToggle({ h4Open, onToggleH4 }: { h4Open: boolean; onToggleH4: () => void }) {
	return (
		<button type="button" className="text-brand text-xs underline" aria-expanded={h4Open} onClick={onToggleH4}>
			{h4Open ? "Hide the H4 lag scan" : "Show the H4 lag scan"}
		</button>
	);
}

function LagScanTable({ rows }: { rows: HypothesisLagDto[] }) {
	return (
		<table aria-label="H4 lag scan" className="w-full text-sm">
			<thead>
				<tr>
					{scanHeadings.map((heading, index) => (
						<th key={heading} scope="col" className={`bg-surface text-muted px-3 py-2 font-medium whitespace-nowrap ${index === 0 ? "text-left" : "text-right"}`}>
							{heading}
						</th>
					))}
				</tr>
			</thead>
			<tbody>
				{rows.map((row) => (
					<tr key={row.lagWeeks} className={`border-hairline border-t ${row.isBest ? "bg-good-subtle" : ""}`}>
						<td className="px-3 py-2 text-left whitespace-nowrap">
							{row.lagWeeks}
							{row.isBest && <span className="text-good"> best</span>}
						</td>
						<Cell>{row.n}</Cell>
						<Cell>{row.effectiveN}</Cell>
						<Cell>
							<Value value={row.pearsonR} format={signedR} missing={notEnough} />
						</Cell>
						<Cell>
							<Value value={row.pRaw} format={formatPValue} missing={notEnough} />
						</Cell>
					</tr>
				))}
			</tbody>
		</table>
	);
}
