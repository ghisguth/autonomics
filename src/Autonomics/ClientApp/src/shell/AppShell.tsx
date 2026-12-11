import { useEffect, useRef, useState } from "react";
import { NavLink, Outlet, matchPath, useLocation } from "react-router";
import { RangePicker } from "../dateRange/RangePicker";
import { RangeSheet } from "../dateRange/RangeSheet";
import { rangeSearch } from "../dateRange/range";
import { routes } from "./routes";
import { ExportMenu } from "./ExportMenu";
import { FitIndexUpload } from "./FitIndexUpload";
import { ReauthBanner } from "./ReauthBanner";
import { ServiceInfo } from "./ServiceInfo";
import { StatusBar } from "./StatusBar";
import { SyncNowButton } from "./SyncNowButton";
import { ThemeToggle } from "./ThemeToggle";

/** The frame around every page: a sticky header (name and nav tabs), the page, and the service footer. */
export function AppShell() {
	const { pathname, search } = useLocation();
	const carried = rangeSearch(search);
	const nav = useRef<HTMLElement>(null);
	const showRange = routes.some((route) => route.usesRange && matchPath({ path: route.path, end: true }, pathname) !== null);

	const [moreRight, setMoreRight] = useState(false);

	// A fade at the right edge says the tab row scrolls; it goes once the last tab is in view.
	useEffect(() => {
		const row = nav.current;
		if (row === null) {
			return undefined;
		}

		const update = () => setMoreRight(row.scrollLeft + row.clientWidth < row.scrollWidth - 1);
		update();
		row.addEventListener("scroll", update, { passive: true });
		window.addEventListener("resize", update);
		return () => {
			row.removeEventListener("scroll", update);
			window.removeEventListener("resize", update);
		};
	}, []);

	// Keep the active tab visible when the tab row scrolls (a phone).
	useEffect(() => {
		nav.current?.querySelector('[aria-current="page"]')?.scrollIntoView({ block: "nearest", inline: "nearest" });
	}, [pathname]);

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
				<ReauthBanner />
				<div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-4 px-4 sm:flex-nowrap">
					<div className="relative w-full min-w-0 flex-none sm:flex-1">
						<nav ref={nav} aria-label="Views" className="flex w-full min-w-0 [scrollbar-width:none] gap-1 overflow-x-auto [&::-webkit-scrollbar]:hidden">
							{routes.map((route) => (
								<NavLink
									key={route.path}
									to={{ pathname: route.path, search: carried }}
									end={route.path === "/"}
									className={({ isActive }) =>
										`inline-flex h-11 items-center border-b-2 px-3 text-sm whitespace-nowrap ${isActive ? "border-brand text-primary font-medium" : "text-muted hover:text-primary border-transparent"}`
									}
								>
									{route.label}
								</NavLink>
							))}
						</nav>
						{moreRight && <div aria-hidden="true" data-testid="nav-more" className="from-surface pointer-events-none absolute inset-y-0 right-0 w-10 bg-linear-to-l to-transparent sm:hidden" />}
					</div>
					{showRange && <RangePicker />}
				</div>
			</header>
			{showRange && (
				<div className="mx-auto w-full max-w-6xl px-4 sm:hidden">
					<RangeSheet />
				</div>
			)}
			<main className="mx-auto w-full max-w-6xl flex-1 px-4 py-6">
				<Outlet />
			</main>
			<footer className="border-hairline border-t px-4 py-3">
				<div className="mx-auto max-w-6xl">
					<ServiceInfo />
				</div>
			</footer>
		</div>
	);
}
