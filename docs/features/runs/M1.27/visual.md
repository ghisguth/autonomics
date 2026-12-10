# M1.27 visual check

Not a browser screenshot: no browser was driven in this run. Checked in jsdom with the real Recharts render
(`TimeSeriesChart.test.tsx`, "TimeSeriesChart y ticks"):

- VO2 values 50.2..52.2: left ticks are 50, 51, 52, 53 (before: 50, 50.75, 51.5, 52.25, 53).
- Span 1.31..1.72: ticks 1.2 to 1.8 in 0.1 steps.
- Steps (bar, 14 500): tick width unchanged at 88 px; Active kcal style bar charts keep `[0, "auto"]`.
- The axis width is at least 20 px label + widest drawn tick chars x 7.5 px (the width is the same at 375 px and 1280 px:
  it depends on the labels, not the viewport).
