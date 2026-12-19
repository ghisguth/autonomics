import { QueryClient, QueryClientProvider, useQuery } from "@tanstack/react-query";
import { lazy, useEffect, useRef, useState, type ReactNode } from "react";
import { BrowserRouter, Route, Routes } from "react-router";
import { createQueryClient, statusQuery } from "./api/queries";
import { prefetchDefaults } from "./offline/prefetchDefaults";
import { attachQueryPersistence, createQueryPersister } from "./offline/queryPersistence";
import { TimeZoneGate } from "./shell/TimeZoneGate";
import { AppShell } from "./shell/AppShell";
import { DashboardPage } from "./shell/DashboardPage";
import { NotFoundPage } from "./shell/Pages";
import { routerBasename, routes, type AppRoute } from "./shell/routes";

// The landing route stays eager; the seven it links to load in their own chunks, behind the boundary inside the shell.
const SettingsPage = lazy(() => import("./settings/SettingsPage").then((m) => ({ default: m.SettingsPage })));
const SummaryPage = lazy(() => import("./summary/SummaryPage").then((m) => ({ default: m.SummaryPage })));
const RunsPage = lazy(() => import("./runs/RunsPage").then((m) => ({ default: m.RunsPage })));
const StrengthPage = lazy(() => import("./strength/StrengthPage").then((m) => ({ default: m.StrengthPage })));
const WellnessPage = lazy(() => import("./wellness/WellnessPage").then((m) => ({ default: m.WellnessPage })));
const BodyPage = lazy(() => import("./body/BodyPage").then((m) => ({ default: m.BodyPage })));
const HypothesesPage = lazy(() => import("./hypotheses/HypothesesPage").then((m) => ({ default: m.HypothesesPage })));

function PageFor({ route }: { route: AppRoute }) {
	switch (route.path) {
		case "/":
			return <DashboardPage />;
		case "/summary":
			return <SummaryPage />;
		case "/runs":
			return <RunsPage />;
		case "/strength":
			return <StrengthPage />;
		case "/wellness":
			return <WellnessPage />;
		case "/body":
			return <BodyPage />;
		case "/hypotheses":
			return <HypothesesPage />;
		case "/settings":
			return <SettingsPage />;
		default:
			return <NotFoundPage />;
	}
}

/** Runs one prefetch pass across every page's default range once a live `/api/status` succeeds after mount. */
function OfflineWarmup({ queryClient, children }: { queryClient: QueryClient; children: ReactNode }) {
	const { data: status, isFetchedAfterMount, isSuccess } = useQuery(statusQuery());
	const warmed = useRef(false);

	useEffect(() => {
		if (!isFetchedAfterMount || !isSuccess || !status?.today || warmed.current) {
			return;
		}

		warmed.current = true;
		void prefetchDefaults(queryClient, status.today);
	}, [queryClient, isFetchedAfterMount, isSuccess, status?.today]);

	return <>{children}</>;
}

/** The app: data layer, router under the base path, and the shell with one route per view; the lazy routes resolve behind the shell's boundary, whose fallback starts with "Loading" because the visual settle waits for it to be gone. */
export default function App({ client }: { client?: QueryClient }) {
	const [ownClient] = useState(() => createQueryClient());
	const activeClient = client ?? ownClient;
	const persist = client === undefined;
	const [restored, setRestored] = useState(!persist);

	useEffect(() => {
		if (!persist) {
			return;
		}

		const persister = createQueryPersister();
		const handle = attachQueryPersistence(activeClient, persister, (status) => {
			void prefetchDefaults(activeClient, status.today);
		});
		let cancelled = false;
		void handle.ready.finally(() => {
			if (!cancelled) {
				setRestored(true);
			}
		});
		return () => {
			cancelled = true;
			handle.dispose();
		};
	}, [activeClient, persist]);

	const tree = (
		<BrowserRouter basename={routerBasename}>
			<Routes>
				<Route element={<AppShell />}>
					{routes.map((route) => (
						<Route key={route.path} path={route.path} element={<PageFor route={route} />} />
					))}
					<Route path="*" element={<NotFoundPage />} />
				</Route>
			</Routes>
		</BrowserRouter>
	);

	return (
		<QueryClientProvider client={activeClient}>
			{restored ? <TimeZoneGate>{persist ? <OfflineWarmup queryClient={activeClient}>{tree}</OfflineWarmup> : tree}</TimeZoneGate> : <p className="text-muted p-4">Loading…</p>}
		</QueryClientProvider>
	);
}
