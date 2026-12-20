# M5.39 — falsifier

## Round 1 — 552227d9 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I planted an untracked copy of `dashboard-phone-light.png` with a PNG tEXt chunk holding a home path
in the scratch worktree and ran `tools/check.py quick --base fb4af75`; I expected `images` to FAIL on it; it did
(`images FAIL 1 docs/images/planted-phone.png`, check RED), and with the plant removed the gate is GREEN, so the green
`images` on the eight real PNGs means their text chunks are clean.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | planted `docs/images/planted-phone.png` (phone light + tEXt with a home path), ran `check.py quick` | Done-when 3 | caught: `images` FAIL on the plant, RED; removed, rerun GREEN |
| E2 | read every PNG's IHDR width and height with python, and `sips -g pixelWidth -g pixelHeight` | Done-when 1 | caught: dashboards 1280x973, four desktop 1024x1100, both phones 780x1688, as the brief says |
| E3 | resolved every `docs/images/*.png` src of README.md on disk, counted `<td` in the gallery | Done-when 2 | caught: all 8 srcs exist; 6 cells, 2 per row; phones `width="250"` `align="center"` |
### Findings
none
### Outside the change
none
### Done-when
- Eight PNGs, sizes and capture — met: IHDR and sips give dashboard-light.png and dashboard-dark.png 1280x973 (full
  page, content ends above the bottom edge), hypotheses.png, runs.png, wellness-recovery.png, wellness-vo2.png
  1024x1100, dashboard-phone-light.png (new) and dashboard-phone-dark.png 780x1688; the dashboards show the B015
  four-tile snapshot with no steps tile (VO2 max, Load focus, Acute:chronic, Last 7 days).
- README row 3 two cells — met: `git diff fb4af75 HEAD -- README.md` shows the `colspan="2"` cell split into two
  `<td align="center">` cells, `width="250"`, dark alt kept, new alt "The dashboard on a phone, light theme".
- No identifier — met: I opened dashboard-light.png, dashboard-dark.png, hypotheses.png, runs.png,
  wellness-recovery.png, wellness-vo2.png, dashboard-phone-light.png and dashboard-phone-dark.png: only the app name,
  nav, dates and health metrics; no e-mail, name, host name, home path or map; no rule of resources/redact.json
  appears; no PNG text chunks (python chunk scan empty), `images`/`redact` ok.
- `make check` (`images`, `redact`) — met: `tools/check.py quick --base fb4af75` in the scratch worktree exit 0,
  GREEN, `images` ok, `redact` ok.
- `make check-task` green — pending: check-task, run by the implementer after the stamp.
### Observations
At README widths the desktop cells render 400x430 and the phone cells 250x541, so row 3 is taller than rows 1 and 2;
the brief fixes `width="250"` for the phones, so this is what was asked.
### Not reviewed
That the capture was GET-only against production cannot be re-derived from the PNGs; taken from the claim. GitHub
rendering itself was not viewed.
