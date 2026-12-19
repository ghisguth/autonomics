import { Suspense, useRef } from "react";
import { NavLink, Outlet, matchPath, useLocation } from "react-router";
import { RangePicker } from "../dateRange/RangePicker";
import { RangeSheet } from "../dateRange/RangeSheet";
import { rangeSearch } from "../dateRange/range";
import { routes } from "./routes";
import { ExportMenu } from "./ExportMenu";
import { FitIndexUpload } from "./FitIndexUpload";
import { ErrorBoundary } from "./ErrorBoundary";
import { OfflineBanner } from "./OfflineBanner";
import { ReauthBanner } from "./ReauthBanner";
import { StatusBar } from "./StatusBar";
import { SyncNowButton } from "./SyncNowButton";
import { ThemeToggle } from "./ThemeToggle";
import { useEdgeFade } from "./useEdgeFade";

/** The frame around every page: a sticky header (name and nav tabs) and the page; the boundary around the outlet keeps the frame up while a lazy page chunk loads, and its fallback starts with "Loading" because the visual settle waits for it to be gone. The error boundary inside the suspense shows a Reload fallback when a page's chunk import fails, keyed by pathname so a navigation starts fresh. */
export function AppShell() {
	const { pathname, search } = useLocation();
	const carried = rangeSearch(search);
	const nav = useRef<HTMLElement>(null);
	const showRange = routes.some((route) => route.usesRange && matchPath({ path: route.path, end: true }, pathname) !== null);

	const moreRight = useEdgeFade(nav, '[aria-current="page"]', pathname);

	return (
		<div className="flex min-h-screen flex-col">
			<header className="border-hairline bg-surface sticky top-0 z-40 border-b">
				<div className="mx-auto flex max-w-6xl flex-wrap items-center px-4 sm:gap-x-4 sm:gap-y-1 sm:py-1">
					<span className="min-w-0 flex-1 truncate text-base font-semibold sm:mr-auto sm:flex-none sm:text-lg">Autonomics</span>
					<StatusBar />
					<SyncNowButton />
					<FitIndexUpload />
					<ExportMenu />
					<ThemeToggle />
				</div>
				<OfflineBanner />
				<ReauthBanner />
				<div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-4 px-4">
					<div className="relative w-full min-w-0 flex-none sm:w-auto sm:max-w-full sm:shrink-0">
						<nav ref={nav} aria-label="Views" className="flex w-full min-w-0 [scrollbar-width:none] gap-1 overflow-x-auto sm:gap-0 [&::-webkit-scrollbar]:hidden">
							{routes.map((route) => (
								<NavLink
									key={route.path}
									to={{ pathname: route.path, search: carried }}
									end={route.path === "/"}
									className={({ isActive }) =>
										`focus-visible:outline-brand inline-flex h-11 items-center border-b-2 px-3 text-sm whitespace-nowrap outline-none focus-visible:outline-2 sm:px-2.5 ${isActive ? "border-brand text-primary font-medium" : "text-muted hover:text-primary border-transparent"}`
									}
								>
									{route.label}
								</NavLink>
							))}
						</nav>
						{moreRight && <div aria-hidden="true" data-testid="nav-more" className="from-surface pointer-events-none absolute inset-y-0 right-0 w-10 bg-linear-to-l to-transparent sm:hidden" />}
					</div>
					{showRange && (
						<div className="ml-auto hidden sm:block">
							<RangePicker />
						</div>
					)}
				</div>
			</header>
			{showRange && (
				<div className="mx-auto w-full max-w-6xl px-4 sm:hidden">
					<RangeSheet />
				</div>
			)}
			<main className="mx-auto w-full max-w-6xl flex-1 px-4 py-6">
				<Suspense fallback={<p className="text-muted text-sm">Loading…</p>}>
					<ErrorBoundary key={pathname}>
						<Outlet />
					</ErrorBoundary>
				</Suspense>
			</main>
		</div>
	);
}
