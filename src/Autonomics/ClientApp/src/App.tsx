import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useState } from "react";
import { BrowserRouter, Route, Routes } from "react-router";
import { createQueryClient } from "./api/queries";
import { TimeZoneGate } from "./shell/TimeZoneGate";
import { AppShell } from "./shell/AppShell";
import { SettingsPage } from "./settings/SettingsPage";
import { DashboardPage } from "./shell/DashboardPage";
import { RunsPage } from "./runs/RunsPage";
import { StrengthPage } from "./strength/StrengthPage";
import { SummaryPage } from "./summary/SummaryPage";
import { WellnessPage } from "./wellness/WellnessPage";
import { BodyPage } from "./body/BodyPage";
import { NotFoundPage } from "./shell/Pages";
import { routerBasename, routes, type AppRoute } from "./shell/routes";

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
		case "/settings":
			return <SettingsPage />;
		default:
			return <NotFoundPage />;
	}
}

/** The app: data layer, router under the base path, and the shell with one route per view. */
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
