import { Link } from "react-router";
import type { AppRoute } from "./routes";

/** A route's page until its milestone task builds it. */
export function PlaceholderPage({ route }: { route: AppRoute }) {
	return (
		<section>
			<h1 className="text-2xl font-semibold">{route.label}</h1>
			<p className="border-hairline bg-surface text-muted mt-4 rounded-lg border p-6 text-sm">Not built yet</p>
		</section>
	);
}

export function NotFoundPage() {
	return (
		<section>
			<h1 className="text-2xl font-semibold">Page not found</h1>
			<p className="text-muted mt-2 text-sm">
				There is nothing at this address.{" "}
				<Link to="/" className="text-brand underline">
					Go to Dashboard
				</Link>
			</p>
		</section>
	);
}
