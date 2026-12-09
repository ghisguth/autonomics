import { ThrottleCard } from "../throttle/ThrottleCard";
import { ThrottleStrip } from "../throttle/ThrottleStrip";

/** The dashboard: the Readiness Throttle first. */
export function DashboardPage() {
	return (
		<section className="flex flex-col gap-6">
			<h1 className="text-2xl font-semibold">Dashboard</h1>
			<ThrottleCard />
			<ThrottleStrip />
		</section>
	);
}
