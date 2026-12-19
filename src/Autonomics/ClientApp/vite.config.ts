import { configDefaults, defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import { VitePWA } from "vite-plugin-pwa";
import fs from "fs";
import path from "path";
import child_process from "child_process";
import { env } from "process";

// The API (dotnet run) listens on https://localhost:5201; the Vite dev server on 5273. Ports differ from LetUsCook's
// 5001/5173 so both projects can run side by side.
const apiTarget = "https://localhost:5201";

// HTTPS for the dev server only: reuse the ASP.NET Core development certificate.
function getHttpsConfig() {
	const baseFolder = env.LOCALAPPDATA !== undefined && env.LOCALAPPDATA !== "" ? `${env.LOCALAPPDATA}/ASP.NET/https` : `${env.HOME}/.aspnet/https`;
	const certificateName = "Autonomics.ClientApp";
	const certFilePath = path.join(baseFolder, `${certificateName}.pem`);
	const keyFilePath = path.join(baseFolder, `${certificateName}.key`);

	if (!fs.existsSync(certFilePath) || !fs.existsSync(keyFilePath)) {
		if (!fs.existsSync(baseFolder)) {
			fs.mkdirSync(baseFolder, { recursive: true });
		}

		if (0 !== child_process.spawnSync("dotnet", ["dev-certs", "https", "--export-path", certFilePath, "--format", "Pem", "--no-password"], { stdio: "inherit" }).status) {
			throw new Error(`Could not create certificate at ${certFilePath}.`);
		}
	}

	return {
		key: fs.readFileSync(keyFilePath),
		cert: fs.readFileSync(certFilePath),
	};
}

const proxied = ["api", "health", "healthz", "readyz", "livez", "swagger", "openapi"];

/** Finds expected files missing from a service worker precache manifest and any URL listed more than once. */
export function findPrecacheIssues(sw: string, expected: readonly string[]): { missing: string[]; duplicates: string[] } {
	const counts = new Map<string, number>();
	for (const match of sw.matchAll(/\burl:"([^"]+)"/g)) {
		counts.set(match[1], (counts.get(match[1]) ?? 0) + 1);
	}
	for (const match of sw.matchAll(/\burl:'([^']+)'/g)) {
		counts.set(match[1], (counts.get(match[1]) ?? 0) + 1);
	}

	const missing = expected.filter((file) => !counts.has(file));
	const duplicates = [...counts.entries()]
		.filter(([, count]) => count > 1)
		.map(([url]) => url)
		.sort();
	return { missing, duplicates };
}

/** Fails the build if Workbox skipped `index.html` or any built file under `assets/` (for example over `maximumFileSizeToCacheInBytes`), or listed any URL more than once. */
function verifyPrecacheCompleteness() {
	let outDir = "dist";
	return {
		name: "autonomics-verify-precache",
		apply: "build" as const,
		enforce: "post" as const,
		configResolved(config: { build: { outDir: string } }) {
			outDir = config.build.outDir;
		},
		closeBundle: {
			order: "post" as const,
			handler() {
				const dist = path.resolve(__dirname, outDir);
				const swPath = path.join(dist, "sw.js");
				if (!fs.existsSync(swPath)) {
					throw new Error(`Precache check failed: ${swPath} was not generated.`);
				}

				const sw = fs.readFileSync(swPath, "utf8");
				const expected = ["index.html"];
				const assetsDir = path.join(dist, "assets");
				const walk = (dir: string) => {
					for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
						const full = path.join(dir, entry.name);
						if (entry.isDirectory()) {
							walk(full);
						} else if (entry.isFile()) {
							expected.push(path.relative(dist, full).split(path.sep).join("/"));
						}
					}
				};
				if (fs.existsSync(assetsDir)) {
					walk(assetsDir);
				}

				const { missing, duplicates } = findPrecacheIssues(sw, expected);
				const problems: string[] = [];
				if (missing.length > 0) {
					problems.push(`missing from sw.js: ${missing.join(", ")}`);
				}
				if (duplicates.length > 0) {
					problems.push(`duplicate entries in sw.js: ${duplicates.join(", ")}`);
				}
				if (problems.length > 0) {
					throw new Error(`Precache check failed: ${problems.join("; ")}`);
				}
			},
		},
	};
}

export default defineConfig(({ command, mode }) => {
	const enableSw = command === "build" && env.VITE_DISABLE_SW !== "1" && !env.VITEST && mode !== "test";
	return {
		base: "/autonomics/",
		plugins: [
			react(),
			tailwindcss(),
			...(enableSw
				? [
						VitePWA({
							registerType: "autoUpdate",
							injectRegister: null,
							strategies: "generateSW",
							includeManifestIcons: false,
							devOptions: { enabled: false },
							manifest: {
								name: "Autonomics",
								short_name: "Autonomics",
								start_url: "/autonomics/",
								scope: "/autonomics/",
								display: "standalone",
								theme_color: "#f9fafb",
								background_color: "#f9fafb",
								icons: [
									{ src: "icon-192.png", sizes: "192x192", type: "image/png" },
									{ src: "icon-512.png", sizes: "512x512", type: "image/png" },
								],
							},
							workbox: {
								// `manifest.webmanifest` is added by vite-plugin-pwa's configureStaticAssets; excluding it here avoids duplicate precache entries.
								globPatterns: ["**/*.{js,css,html,png,svg,woff2,ico}"],
								// Above the largest built asset so Workbox never skips a bundle silently (checked by verifyPrecacheCompleteness).
								maximumFileSizeToCacheInBytes: 5 * 1024 * 1024,
								navigateFallback: "index.html",
								navigateFallbackDenylist: [/^\/autonomics\/api\//, /^\/autonomics\/(?:health|healthz|readyz|livez|swagger|openapi)(?:\/|$)/],
							},
						}),
						verifyPrecacheCompleteness(),
					]
				: []),
		],
		server:
			command === "serve"
				? {
						proxy: Object.fromEntries(proxied.map((p) => [`/autonomics/${p}`, { target: apiTarget, secure: false, changeOrigin: true }])),
						port: 5273,
						https: getHttpsConfig(),
					}
				: undefined,
		resolve: {
			alias: {
				"@": path.resolve(__dirname, "./src"),
			},
		},
		build: {
			rollupOptions: {
				output: {
					// The chart library is shared by every chart page: one chunk of its own, so no single chunk carries every page.
					manualChunks(id) {
						if (id.includes("node_modules/recharts")) {
							return "recharts";
						}
					},
				},
			},
		},
		test: {
			globals: true,
			css: true,
			// Vitest does not derive import.meta.env.BASE_URL from `base`; pin it so tests see the production path.
			env: { BASE_URL: "/autonomics/" },
			projects: [
				{
					extends: true,
					test: {
						name: "client",
						// `visual/*.spec.ts` are Playwright specs (make visual); `verifyPrecache.test.ts` imports vite.config.ts and runs under Node.
						exclude: [...configDefaults.exclude, "visual/**/*.spec.ts", "verifyPrecache.test.ts"],
						environment: "jsdom",
						setupFiles: "./src/test/setup.ts",
					},
				},
				{
					extends: true,
					test: {
						name: "build",
						include: ["verifyPrecache.test.ts"],
						environment: "node",
						setupFiles: [],
					},
				},
			],
		},
	};
});
