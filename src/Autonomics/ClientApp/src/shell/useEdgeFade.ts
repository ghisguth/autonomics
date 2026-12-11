import { useEffect, useState, type RefObject } from "react";

/**
 * For a horizontally scrolling row of tabs: keeps the active one in view (on mount and whenever `activeKey` changes) and
 * says whether more tabs are cut off at the right edge, so the caller can draw a fade until the last tab is in view.
 */
export function useEdgeFade(row: RefObject<HTMLElement | null>, activeSelector: string, activeKey: string): boolean {
	const [moreRight, setMoreRight] = useState(false);

	useEffect(() => {
		const element = row.current;
		if (element === null) {
			return undefined;
		}

		const update = () => setMoreRight(element.scrollLeft + element.clientWidth < element.scrollWidth - 1);
		update();
		element.addEventListener("scroll", update, { passive: true });
		window.addEventListener("resize", update);
		return () => {
			element.removeEventListener("scroll", update);
			window.removeEventListener("resize", update);
		};
	}, [row]);

	useEffect(() => {
		row.current?.querySelector(activeSelector)?.scrollIntoView({ block: "nearest", inline: "nearest" });
	}, [row, activeSelector, activeKey]);

	return moreRight;
}
