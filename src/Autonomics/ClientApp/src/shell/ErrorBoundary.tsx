import { Component, type ReactNode } from "react";

interface ErrorBoundaryState {
	failed: boolean;
}

/** Catches a render error below it — a rejected lazy chunk import after a redeploy, a flaky network — and shows a Reload fallback in the shell instead of blanking the whole app. AppShell keys it by pathname, so a navigation starts fresh. */
export class ErrorBoundary extends Component<{ children: ReactNode }, ErrorBoundaryState> {
	override state: ErrorBoundaryState = { failed: false };

	static getDerivedStateFromError(): ErrorBoundaryState {
		return { failed: true };
	}

	render(): ReactNode {
		if (this.state.failed) {
			return (
				<div className="flex flex-col items-start gap-3 py-10">
					<p className="text-muted text-sm">This page failed to load. Reload the app to try again.</p>
					<button
						type="button"
						className="border-hairline bg-surface text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 items-center justify-center rounded-md px-4 text-sm outline-none focus-visible:outline-2"
						onClick={() => window.location.reload()}
					>
						Reload
					</button>
				</div>
			);
		}

		return this.props.children;
	}
}
