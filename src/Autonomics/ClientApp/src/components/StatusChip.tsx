import type { ReactNode } from "react";
import type { Tone } from "../format/labels";

const toneClasses: Readonly<Record<Tone, string>> = {
	good: "bg-good-subtle text-good",
	caution: "bg-caution-subtle text-caution",
	bad: "bg-bad-subtle text-bad",
	neutral: "border border-hairline-strong bg-surface text-muted",
};

/** A small pill for a status: the tone colours it, the text always says it (never colour alone). */
export function StatusChip({ tone, children }: { tone: Tone; children: ReactNode }) {
	return <span className={`inline-block rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap ${toneClasses[tone]}`}>{children}</span>;
}
