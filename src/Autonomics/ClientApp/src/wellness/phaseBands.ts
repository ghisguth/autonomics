import type { Vo2PhaseDto } from "../api/types";
import type { ChartBand } from "../components/charts/types";

const tone = { improvement: "good", decline: "bad", plateau: "neutral" } as const;
const label = { improvement: "Improvement", decline: "Decline", plateau: "Plateau" } as const;

/** The tone of a phase kind, shared by the chart bands and the phase table. */
export function phaseTone(kind: Vo2PhaseDto["kind"]): ChartBand["tone"] {
	return tone[kind];
}

/** The name of a phase kind. */
export function phaseLabel(kind: Vo2PhaseDto["kind"]): string {
	return label[kind];
}

/** One band per phase, shaded by its kind (never by the sign of `change`), over its real unclipped dates. */
export function phaseBands(phases: readonly Vo2PhaseDto[]): ChartBand[] {
	return phases.map((phase) => ({ from: phase.start, to: phase.end, tone: tone[phase.kind], label: label[phase.kind] }));
}
