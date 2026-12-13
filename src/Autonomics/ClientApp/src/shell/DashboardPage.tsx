import { GettingStartedCard } from "../dashboard/GettingStartedCard";
import { TrainingSnapshot } from "../dashboard/TrainingSnapshot";
import { ThrottleCard } from "../throttle/ThrottleCard";
import { ThrottleStrip } from "../throttle/ThrottleStrip";

/** The dashboard: the Readiness Throttle first, the training snapshot below it. */
export function DashboardPage() {
	return (
		<section className="flex flex-col gap-6">
			<h1 className="sr-only">Dashboard</h1>
			<ThrottleCard />
			<GettingStartedCard />
			<ThrottleStrip />
			<TrainingSnapshot />
		</section>
	);
}
