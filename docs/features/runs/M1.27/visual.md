# M1.27 visual check

Rendered in headless Chrome for Testing (Playwright's cached build) against a Vite dev server, with a throwaway page
(deleted afterwards, not committed) drawing three real `TimeSeriesChart`s: VO2 max line (values 50.2..52.2), Steps
bars (8 000..14 650) and Active kcal bars (400..780). Screenshots: `vo2-steps-kcal-375.png` and
`vo2-steps-kcal-1280.png` (window 375 and 1280 px wide; at 375 px the page is clipped at the right edge by the
screenshot window, the left axis is fully visible).

- VO2: left ticks 50, 51, 52, 53 at both widths (before: 50, 50.75, 51.5, 52.25, 53); the rotated unit label
  clears them.
- Steps (5 digits, 16000) and Active kcal (3 digits): ticks unchanged, the rotated unit label clears the widest tick.
