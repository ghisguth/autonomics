import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { lazy, useState } from "react";
import { BrowserRouter, Route, Routes } from "react-router";
import { createQueryClient } from "./api/queries";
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

/** The app: data layer, router under the base path, and the shell with one route per view; the lazy routes resolve behind the shell's boundary, whose fallback starts with "Loading" because the visual settle waits for it to be gone. */
export default function App({ client }: { client?: QueryClient }) {
	const [ownClient] = useState(() => createQueryClient());

	return (
		<QueryClientProvider client={client ?? ownClient}>
			<TimeZoneGate>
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
			</TimeZoneGate>
		</QueryClientProvider>
	);
}
