/** The anchor id of a routine's section (by its index in the API's order), for the pills of the overview. */
export function routineAnchor(index: number): string {
	return `routine-${index}`;
}
