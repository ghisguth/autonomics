import { Link } from "react-router";
import { inlineLink } from "../components/linkStyles";

export function NotFoundPage() {
	return (
		<section>
			<h1 className="text-2xl font-semibold">Page not found</h1>
			<p className="text-muted mt-2 text-sm">
				There is nothing at this address.{" "}
				<Link to="/" className={inlineLink}>
					Go to Dashboard
				</Link>
			</p>
		</section>
	);
}
