/** The localStorage key `index.html` reads before the first paint. */
export const THEME_KEY = "autonomics_theme";

export function isDark(): boolean {
	return document.documentElement.classList.contains("dark");
}

/** Switches `<html>` between the light and the dark tokens and remembers the choice. */
export function applyTheme(dark: boolean): void {
	document.documentElement.classList.toggle("dark", dark);
	localStorage.setItem(THEME_KEY, dark ? "dark" : "light");
}
