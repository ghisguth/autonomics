import { useSearchParams } from "react-router";
import { resolveRange, type DateRange } from "./range";
import { useToday } from "./useToday";

/** The range in the URL as `{ from, to, preset }`, ready for the API's `from=&to=`; the default when the URL has none. */
export function useDateRange(): DateRange {
	const [params] = useSearchParams();
	return resolveRange(params, useToday());
}
