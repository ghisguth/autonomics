# M1.28 rendered proof

Vite dev server (the API was not running, so the pages show HTTP 500 cards; the shell layout is what is measured),
headless Chrome through the DevTools protocol, route `/autonomics/`.

| Viewport | innerWidth | scrollWidth | Views nav width | Range picker width | select height |
| :-- | --: | --: | --: | --: | --: |
| 375x812 | 375 | 375 | 343 | 343 (own line, nav bottom 128 = picker top 128) | 44 |
| 1280x800 | 1280 | 1280 | 700 | 404 (same row as the nav, top 44) | 36 |

Screenshots: `after-375.png`, `after-1280.png`. Before (from the task row, local deployment, 375x812): nav width 0,
scrollWidth 488.
