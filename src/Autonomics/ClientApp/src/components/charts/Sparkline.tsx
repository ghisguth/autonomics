import { sparklineGeometry, SPARKLINE_HEIGHT, SPARKLINE_WIDTH, type SparklinePoint } from "./sparklineGeometry";
import type { ChartBand } from "./types";

const bandFill: Readonly<Record<ChartBand["tone"], string>> = { good: "var(--chart-band-positive)", bad: "var(--chart-band-negative)", neutral: "var(--chart-band-neutral)" };

/**
 * A line without axes, about 40 px tall by default (`height`) and as wide as its parent, over day-span bands (`ChartBand`) and per-day ranges. It states nothing the tile's text does not say, so it is hidden from the
 * screen reader. Nothing is drawn without a value.
 */
export function Sparkline({ from, to, points, bands = [], color = 1, height = "h-10" }: { from: string; to: string; points: readonly SparklinePoint[]; bands?: readonly ChartBand[]; color?: 1 | 2 | 3 | 4 | 5 | 6; height?: string }) {
	const geometry = sparklineGeometry({ from, to }, points, bands);
	if (geometry.path === "") {
		return null;
	}

	return (
		<svg aria-hidden="true" viewBox={`0 0 ${SPARKLINE_WIDTH} ${SPARKLINE_HEIGHT}`} preserveAspectRatio="none" className={`${height} w-full`}>
			{geometry.bands.map((band) => (
				<rect key={`${band.x}-${band.tone}`} data-band={band.tone} x={band.x} y={0} width={band.width} height={SPARKLINE_HEIGHT} fill={bandFill[band.tone]} />
			))}
			{geometry.ranges.map((range) => (
				<path key={range} data-range d={range} fill={bandFill.good} stroke="none" />
			))}
			<path data-line d={geometry.path} fill="none" stroke={`var(--chart-${color})`} strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" vectorEffect="non-scaling-stroke" />
		</svg>
	);
}
