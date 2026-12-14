import { configDefaults, defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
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

export default defineConfig(({ command }) => ({
	base: "/autonomics/",
	plugins: [react(), tailwindcss()],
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
		// `visual/*.spec.ts` are Playwright specs (make visual); vitest only runs the `*.test.ts` files.
		exclude: [...configDefaults.exclude, "visual/**/*.spec.ts"],
		environment: "jsdom",
		setupFiles: "./src/test/setup.ts",
		css: true,
		// Vitest does not derive import.meta.env.BASE_URL from `base`; pin it so tests see the production path.
		env: { BASE_URL: "/autonomics/" },
	},
}));
