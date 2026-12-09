import { NavLink, Outlet, matchPath, useLocation } from "react-router";
import { RangePicker } from "../dateRange/RangePicker";
import { rangeSearch } from "../dateRange/range";
import { routes } from "./routes";
import { ServiceInfo } from "./ServiceInfo";

/** The frame around every page: a sticky header (name and nav tabs), the page, and the service footer. */
export function AppShell() {
	const { pathname, search } = useLocation();
	const carried = rangeSearch(search);
	const showRange = routes.some((route) => route.usesRange && matchPath({ path: route.path, end: true }, pathname) !== null);

	return (
		<div className="flex min-h-screen flex-col">
			<header className="border-hairline bg-surface sticky top-0 z-40 border-b">
				<div className="mx-auto flex max-w-6xl items-center gap-4 px-4 py-2">
					<span className="text-lg font-semibold">Autonomics</span>
				</div>
				<div className="mx-auto flex max-w-6xl items-center gap-4 px-4">
					<nav aria-label="Views" className="flex min-w-0 flex-1 [scrollbar-width:none] gap-1 overflow-x-auto [&::-webkit-scrollbar]:hidden">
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
					{showRange && <RangePicker />}
				</div>
			</header>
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
