import { useSearchParams } from "react-router";
import { withCustomRange, withPreset, type DateRange } from "./range";

/** The handler that writes a stepped range into the URL: a preset when the step lands on one, else explicit days. */
export function useRangeShift(): (next: DateRange) => void {
	const [params, setParams] = useSearchParams();
	return (next) => setParams(next.preset === null ? withCustomRange(params, next.from, next.to) : withPreset(params, next.preset));
}
