/** Link-like actions (card links, "Back to today"): quiet muted text that darkens on hover and underlines. */
export const actionLink = "text-muted hover:text-primary outline-none focus-visible:outline-2 focus-visible:outline-brand inline-flex items-center gap-1 rounded text-sm font-medium whitespace-nowrap underline-offset-4 hover:underline";

/** Links inside a sentence: neutral text with a soft hairline underline that darkens on hover. */
export const inlineLink = "text-primary decoration-hairline-strong underline underline-offset-2 hover:decoration-current outline-none focus-visible:outline-2 focus-visible:outline-brand rounded";

/** The date button: inherited colour with an always-visible hairline underline that darkens on hover, 44 px tall on mobile and 32 px from `sm` up (the `JudgingInfo` sizing precedent). The `-mx-2` pulls the 8 px of padding back out of the box, so the text sits on the cell's own edge while the tap target keeps its width inside a `px-3` cell. */
export const dateButton = "inline-flex h-11 items-center -mx-2 px-2 cursor-pointer rounded-sm underline decoration-hairline-strong underline-offset-2 hover:decoration-current sm:h-8 focus-visible:outline-2 focus-visible:outline-brand";
