import type { BodyMeasurementDto } from "../api/types";
import { Value } from "../components/Value";
import { formatDecimal, formatKg, formatSigned, formatSignedKg } from "../format/number";
import { formatShortDay } from "../format/time";
import { changeOver } from "./bodyChange";
import type { BodyKey } from "./bodyFamilies";

interface Metric {
	readonly name: string;
	readonly key: BodyKey;
	readonly latest: (value: number) => string;
	readonly change: (value: number) => string;
}

const metrics: readonly Metric[] = [
	{ name: "Weight", key: "weightKg", latest: (value) => formatKg(value), change: (value) => formatSignedKg(value) },
	{ name: "Body fat", key: "bodyFatPercent", latest: (value) => `${formatDecimal(value)} %`, change: (value) => `${formatSigned(value)} pp` },
	{ name: "Fat-free mass", key: "fatFreeKg", latest: (value) => formatKg(value), change: (value) => formatSignedKg(value) },
];

/** The latest weight, body fat and fat-free mass of the range and how much each moved; no tone, because no definition says which way is better for body mass. */
export function ChangeStrip({ readings }: { readings: readonly BodyMeasurementDto[] }) {
	return (
		<div className="grid grid-cols-3 gap-2 sm:gap-4">
			{metrics.map((metric) => {
				const result = changeOver(readings, metric.key);
				return (
					<div key={metric.name} role="group" aria-label={metric.name} className="border-hairline bg-surface rounded-lg border p-3 sm:p-4">
						<div className="text-secondary text-xs">{metric.name}</div>
						<div className="text-xl font-semibold tabular-nums sm:text-2xl">
							<Value value={result?.latest ?? null} format={metric.latest} />
						</div>
						<div className="text-secondary text-xs">
							<div>
								<Value value={result?.change ?? null} format={metric.change} />
							</div>
							{result?.change != null && <div>since {formatShortDay(result.startDate)}</div>}
						</div>
					</div>
				);
			})}
		</div>
	);
}
