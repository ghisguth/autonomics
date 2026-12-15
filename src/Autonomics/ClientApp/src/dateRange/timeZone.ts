import { createContext, useContext } from "react";

/** The calendar zone the server publishes as `timeZone` on `GET /api/status`; `null` until `TimeZoneGate` knows it. */
export const TimeZoneContext = createContext<string | null>(null);

/** The current day the server publishes as `today` on `GET /api/status`; `null` until `TimeZoneGate` knows it. */
export const ServerTodayContext = createContext<string | null>(null);

/** The configured calendar zone; there is no fallback, so a component outside `TimeZoneGate` fails loudly. */
export function useTimeZone(): string {
	const timeZone = useContext(TimeZoneContext);
	if (timeZone === null) {
		throw new Error("useTimeZone outside TimeZoneGate");
	}

	return timeZone;
}
