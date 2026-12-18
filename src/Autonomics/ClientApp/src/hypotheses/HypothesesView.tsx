import type { ReactNode } from "react";
import type { HypothesisDto, HypothesesResponse } from "../api/types";
import { StatusChip } from "../components/StatusChip";
import { Value } from "../components/Value";
import { ZEBRA_ABOVE_ROWS } from "../components/zebra";
import { formatPValue, formatSigned } from "../format/number";
import { lagText, statementFor, verdictLabels, weekRange } from "./labels";

const notEnough = "Not enough data for this test";
const signedR = (value: number) => formatSigned(value, 3);
const headings = ["Test", "Lag", "n", "n_eff", "r", "p", "p (BH)", "Verdict"];

/** The 14 hypothesis tests as the API computed them: a header line, the table at `sm:` and up, cards below. */
export function HypothesesView({ data }: { data: HypothesesResponse }) {
	return (
		<div className="flex flex-col gap-4">
			<p className="text-secondary text-sm">
				{data.weeks} weeks · {weekRange(data.firstWeek, data.lastWeek)} · {data.familySize} of {data.tests.length} tests evaluable · BH q = 0.05
			</p>
			<div className="hidden sm:block">
				<div className="border-hairline bg-surface w-full overflow-x-auto rounded-lg border">
					<table aria-label="Hypothesis tests" className="w-full text-sm">
						<thead>
							<tr>
								{headings.map((heading, index) => (
									<th key={heading} scope="col" className={`bg-surface text-secondary px-3 py-2 font-medium whitespace-nowrap ${index === 0 ? "text-left" : "text-right"}`}>
										{heading}
									</th>
								))}
							</tr>
						</thead>
						<tbody>
							{data.tests.map((test, index) => (
								<TestRow key={test.key} test={test} index={index} zebra={data.tests.length > ZEBRA_ABOVE_ROWS} />
							))}
						</tbody>
					</table>
				</div>
			</div>
			<ul className="flex flex-col gap-4 sm:hidden">
				{data.tests.map((test) => (
					<TestCard key={test.key} test={test} />
				))}
			</ul>
		</div>
	);
}

function Cell({ children }: { children: ReactNode }) {
	return <td className="px-3 py-2 text-right whitespace-nowrap tabular-nums">{children}</td>;
}

function TestRow({ test, index, zebra }: { test: HypothesisDto; index: number; zebra: boolean }) {
	const verdict = verdictLabels[test.verdict];
	return (
		<tr className={`border-hairline border-t ${zebra && index % 2 === 1 ? "bg-surface-muted" : ""}`}>
			<td className="px-3 py-2 text-left whitespace-nowrap">
				{test.key} <span className="text-muted block text-xs">{statementFor(test.predictor, test.outcome)}</span>
				{test.signAsExpected === false && <span className="text-caution block text-xs">Opposite of expected</span>}
			</td>
			<td className="px-3 py-2 text-right whitespace-nowrap">{lagText(test.lagWeeks)}</td>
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

function TestCard({ test }: { test: HypothesisDto }) {
	const verdict = verdictLabels[test.verdict];
	return (
		<li className="border-hairline bg-surface rounded-lg border p-4">
			<div className="flex items-start justify-between gap-2">
				<div>
					<p className="font-medium">{test.key}</p>
					<p className="text-muted text-xs">{statementFor(test.predictor, test.outcome)}</p>
					{test.signAsExpected === false && <p className="text-caution text-xs">Opposite of expected</p>}
				</div>
				<StatusChip tone={verdict.tone}>{verdict.label}</StatusChip>
			</div>
			<dl className="mt-3 grid grid-cols-2 gap-x-4 gap-y-1 text-sm">
				<Field name="Lag">{lagText(test.lagWeeks)}</Field>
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
