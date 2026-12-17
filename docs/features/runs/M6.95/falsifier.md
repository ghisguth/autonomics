# M6.95 — falsifier

## Round 1 — d2e3e5e6 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I set `plural`'s many-form to `"days!"` and ran `npx vitest run src/throttle/`; I expected the
strip's summary assertions red; three went red (`2 days!` twice, `5 days!`), the `1 day` one-form stayed green.
I also unhooked the helper's remaining button (E2); I expected the Shift test red; it went red alone.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `plural` many-form → `"days!"` in `src/format/number.ts` (scratch worktree), then `npx vitest run src/throttle/` | Done-when 6 | caught: 3 red — ThrottleStrip.test.tsx "asks for the selected range" (:45) and "follows a custom range" (:53) render `2 days!`; ThrottleStripView.test.tsx "counts the conditions..." (:77) renders `5 days!`; the `1 day` assertion (:99) stays green; 59/62 passed, exit 1 |
| E2 | `renderWithNavigate.tsx`: the Shift button navigates to `url` instead of `shiftUrl` (scratch worktree), then `npx vitest run src/throttle/` | bug class: dead test-only control in the shared helper | caught: the lone Shift test "drops the preview when the selection leaves the loaded range" goes red — the range never changes; 61/62 passed, exit 1 |
### Findings
none
### Outside the change
none
### Done-when
- View calls `plural(days.length, "day", "days")` at :147 — met: `git grep '=== 1 ? "day"' -- src/throttle/` exit 1
- `renderWithNavigate` parameterised, file generic — met: `git grep "2026-" -- src/test/renderWithNavigate.tsx` exit 1
- Widen button, test, `passes-at-base` gone — met: `git grep "Widen to October" -- src/` exit 1; Shift test read
- `npx vitest run src/throttle/` and `make check` green — met: 62 tests passed exit 0; `make check` GREEN exit 0
- `make visual`: no shot changes — met: `git diff 20e1571..HEAD -- '*.png' '*baselines*'` empty; 30.4s per claim
- Falsifier experiment: many-form change goes red — met: E1 caught (3 failed, 59 passed, exit 1)
- `make check` then `make check-task` green — pending: lane mode, main runs `make check-task` after `make land`
### Observations
none
### Not reviewed
`make check-task` (lane mode; main after land). `make visual` not re-run: no PNG changed since BASE and the
rendered text is byte-identical (E1), so there was no doubt to test.
