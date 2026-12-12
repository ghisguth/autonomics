import { useSearchParams } from "react-router";
import { resolveRange, type DateRange } from "./range";
import { useTimeZone } from "./timeZone";

/** The range in the URL as `{ from, to, preset }`, ready for the API's `from=&to=`; the default when the URL has none. */
export function useDateRange(): DateRange {
	const [params] = useSearchParams();
	const timeZone = useTimeZone();
	return resolveRange(params, new Date(), timeZone);
}
