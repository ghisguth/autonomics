import { useEffect, useState } from "react";
import { fetchStatus } from "./api/client";
import type { DependencyStatus, StatusResponse } from "./api/types";

const dependencyLabel: Record<DependencyStatus, string> = {
	notConfigured: "not configured",
	reachable: "reachable",
	unreachable: "unreachable",
};

function DependencyValue({ status }: { status: DependencyStatus }) {
	const tone = status === "reachable" ? "text-good" : status === "unreachable" ? "text-bad" : "text-muted";
	return <span className={tone}>{dependencyLabel[status]}</span>;
}

/** The bootstrap page: proves the SPA is served under /autonomics/ and can reach the API. */
export default function App() {
	const [status, setStatus] = useState<StatusResponse | null>(null);
	const [error, setError] = useState<string | null>(null);

	useEffect(() => {
		const controller = new AbortController();
		fetchStatus(controller.signal)
			.then(setStatus)
			.catch((e: unknown) => {
				if (!controller.signal.aborted) {
					setError(e instanceof Error ? e.message : String(e));
				}
			});
		return () => controller.abort();
	}, []);

	return (
		<main className="mx-auto max-w-2xl p-6">
			<h1 className="text-2xl font-semibold">Autonomics</h1>
			<p className="text-muted mt-1">Health and fitness, from raw Garmin data. Features arrive milestone by milestone.</p>
			<section aria-label="Service status" className="border-hairline bg-surface mt-6 rounded-lg border p-4">
				<h2 className="text-secondary text-sm font-medium">Service status</h2>
				{error && <p className="text-bad mt-2">API unreachable: {error}</p>}
				{!error && !status && <p className="text-muted mt-2">Loading…</p>}
				{status && (
					<dl className="mt-2 grid grid-cols-2 gap-y-1 text-sm tabular-nums">
						<dt className="text-muted">Version</dt>
						<dd>{status.version}</dd>
						<dt className="text-muted">Environment</dt>
						<dd>{status.environment}</dd>
						<dt className="text-muted">Database</dt>
						<dd>
							<DependencyValue status={status.database} />
						</dd>
						<dt className="text-muted">Blob database</dt>
						<dd>
							<DependencyValue status={status.blobDatabase} />
						</dd>
					</dl>
				)}
			</section>
		</main>
	);
}
