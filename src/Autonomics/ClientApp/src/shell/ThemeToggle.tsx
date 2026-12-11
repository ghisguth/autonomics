import { Moon, Sun } from "lucide-react";
import { useState } from "react";
import { applyTheme, isDark } from "./theme";

/** The icon is picked in JS (Sun when dark, Moon when light): themes differ in token values only, never in markup. */
export function ThemeToggle() {
	const [dark, setDark] = useState(isDark);
	const Icon = dark ? Sun : Moon;
	const label = dark ? "Switch to light theme" : "Switch to dark theme";

	return (
		<button
			type="button"
			aria-label={label}
			title={label}
			className="text-muted hover:text-primary hover:bg-surface-muted focus-visible:outline-brand inline-flex h-11 w-11 items-center justify-center rounded-md outline-none focus-visible:outline-2 sm:h-9 sm:w-9"
			onClick={() => {
				applyTheme(!dark);
				setDark(!dark);
			}}
		>
			<Icon className="h-4 w-4" aria-hidden />
		</button>
	);
}
