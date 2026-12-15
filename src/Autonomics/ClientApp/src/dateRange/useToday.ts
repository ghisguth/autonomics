import { useContext, useEffect, useState } from "react";
import { currentDay, todayIn } from "./range";
import { ServerTodayContext, useTimeZone } from "./timeZone";

const DAY_CHECK_MS = 60_000;

/** The current day: today in the server's calendar zone, or the day after when `GET /api/status` reports it, re-read on focus, on becoming visible and each minute, so an open tab rolls over at midnight. */
export function useToday(): string {
	const timeZone = useTimeZone();
	const serverToday = useContext(ServerTodayContext);
	const [today, setToday] = useState(() => todayIn(new Date(), timeZone));
	useEffect(() => {
		const refresh = () => {
			if (document.visibilityState === "visible") {
				setToday(todayIn(new Date(), timeZone));
			}
		};
		const id = setInterval(refresh, DAY_CHECK_MS);
		window.addEventListener("focus", refresh);
		document.addEventListener("visibilitychange", refresh);
		return () => {
			clearInterval(id);
			window.removeEventListener("focus", refresh);
			document.removeEventListener("visibilitychange", refresh);
		};
	}, [timeZone]);
	return currentDay(today, serverToday);
}
