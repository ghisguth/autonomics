import { useQuery } from "@tanstack/react-query";
import { statusQuery } from "../api/queries";
import type { DependencyStatus } from "../api/types";

const dependencyLabel: Record<DependencyStatus, string> = {
	notConfigured: "not configured",
	reachable: "reachable",
	unreachable: "unreachable",
};

function DependencyValue({ status }: { status: DependencyStatus }) {
	const tone = status === "reachable" ? "text-good" : status === "unreachable" ? "text-bad" : "text-muted";
	return <span className={tone}>{dependencyLabel[status]}</span>;
}

/** The read-only System status card on Settings: the version, commit, environment and dependency state from `GET /api/status`. */
export function ServiceInfo() {
	const { data: status, error } = useQuery(statusQuery());

	return (
		<section aria-labelledby="system-status-heading" className="border-hairline bg-surface text-muted flex flex-col gap-3 rounded-lg border p-4 text-sm">
			<h2 id="system-status-heading" className="text-primary text-lg font-semibold">
				System status
			</h2>
			{error && <p className="text-bad">API unreachable: {error.message}</p>}
			{!error && !status && <p>Loading…</p>}
			{status && (
				<dl className="flex flex-wrap gap-x-6 gap-y-1 tabular-nums">
					<div className="flex min-w-0 gap-1.5">
						<dt>Version</dt>
						<dd className="text-secondary min-w-0 break-all">{status.version}</dd>
					</div>
					<div className="flex min-w-0 gap-1.5">
						<dt>Commit</dt>
						{status.commit ? (
							<dd className="text-secondary min-w-0 break-all" title={status.commit}>
								{status.commit.slice(0, 12)}
							</dd>
						) : (
							<dd className="text-muted min-w-0 break-all">unknown</dd>
						)}
					</div>
					<div className="flex min-w-0 gap-1.5">
						<dt>Environment</dt>
						<dd className="text-secondary min-w-0 break-all">{status.environment}</dd>
					</div>
					<div className="flex min-w-0 gap-1.5">
						<dt>Database</dt>
						<dd>
							<DependencyValue status={status.database} />
						</dd>
					</div>
					<div className="flex min-w-0 gap-1.5">
						<dt>Blob database</dt>
						<dd>
							<DependencyValue status={status.blobDatabase} />
						</dd>
					</div>
				</dl>
			)}
		</section>
	);
}
