# M4.32 — falsifier

## Round 1 — b97d735f (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I rendered `TapeChange` (throwaway test in my worktree) with Biceps left only on the first of two
readings and right only on the last; I expected the faint date right after the left value; the Last cell reads
`38.0 / 37.0 Nov 10`, so the Nov 10 date sits after 37.0, measured on Nov 12. I also deleted
`button.current?.focus()` in `JudgingInfo` and, separately, the `if (!open)` guard plus the cleanup; all 51 runs
tests stayed green both times.
### Findings
1. Tape table, multi-sided sites: `join` (`body/TapeChange.tsx`) attaches one day to the whole `left / right` text,
   picked from the first side whose day differs from the header. The brief says "a side value whose own date differs
   from its column header gets that date after it". With left only on reading 1 and right only on reading 2 the Last
   cell is `38.0 / 37.0` with `Nov 10` after it: it reads as if 37.0 were on Nov 10, so a value still sits under
   a wrong date, the exact thing (3) removes. Reproduce with two readings `{ bicepsLeftCm: 38 }` and
   `{ bicepsRightCm: 37 }` and print the Biceps row. Smallest fix: give each side its own day and render the faint
   date after that side's text, before the ` / `. Add a limb case to `TapeChange.test.tsx`.
2. The refocus half of the Escape test cannot fail. `screen.getByRole("heading", { level: 2 }).focus()` is a no-op
   because the `h2` has no `tabindex`, so focus stays on the button from the click (I logged
   `document.activeElement`: BUTTON). With `button.current?.focus()` deleted the test still passes. Smallest fix:
   move focus to a focusable element (or give the heading `tabindex="-1"` in the test), assert the button does not
   have focus before Escape, then assert it does after.
3. "Listeners only while open" (a Known trap of the brief and part of the claim) has no test. With the open guard
   and the cleanup both removed, Escape on any page with the panel closed would move focus to every info button, and
   no test notices. Smallest fix: one case that presses Escape while closed with focus elsewhere and asserts the
   focus did not move (it fails under that mutation).
### Done-when
- `wellnessFamilies.test.ts` Max HR point — met: the new case is red on the base line, green on HEAD (claim; the
  diff shows `point` vs `bar`).
- `RunGroupView.test.tsx` rewritten on `aria-expanded` and visibility, Escape and outside/inside pointer — partly:
  removing `hidden` turned 2 red, dropping the panel `contains` check turned the inside case red; the refocus
  assertion is vacuous (finding 2).
- New `TapeChange.test.tsx` — met as written (base `TapeChange.tsx` restored: 2 of its 3 cases red, plus the
  BodyView one-reading case); misses the multi-sided case where the code is wrong (finding 1).
- `SummaryCardsView.test.tsx` grid — met: forcing `xl:grid-cols-4` in both branches turns the new case red.
- `make visual` baselines — met: I opened all four old/new PNGs. `empty-summary-desktop-light` changes from three
  cards plus an empty fourth column to three cards filling the row; `wellness-vitals-desktop-light` shows Max HR as
  dots on a 100-180 axis. No other PNG changed. Report not written yet, so the `## Visual baselines` lines are
  unchecked.
- `make check` / `make check-task` — not run by me (out of my remit).
### Observations
- `BodyView.test.tsx` is outside the Scope's touch list but under "Existing tests on this path"; the change follows
  the intended behaviour change, so it is fine.
- BACKUP-RESTORE "After a killed restore" matches `db-restore.sh` on names (`postgres-backup`,
  `aut-pg-restore-<pid>`, `restore-from-<pid>-*`, `.partial`, `deploy/autonomics`). "SUSPEND is True: resume it"
  ignores the script's rule that a CronJob suspended before the restore stays suspended; one clause would cover
  it. The doc also does not say that a killed local `kubectl exec` may leave `pg_restore` running in the pod until
  the pod is deleted.
- On macOS bash 3.2 the EXIT trap does run on SIGHUP (probed), so "a closed terminal that escalates" is right.
### Not reviewed
Mobile and dark baselines opened only via their light/desktop twins; `make visual` not re-run.

## Round 2 — c550f734 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the round 1 limb probe at c550f734; I expected each date after its own side; the Last cell is
now `38.0Nov 10 / 37.0` (and `37.0 / 36.0Nov 10` with right only on the first reading). Restoring the round 1
`TapeChange.tsx` turns the new Biceps case red; deleting `button.current?.focus()` turns the Escape case red; deleting
the `if (!open)` guard turns "listens for Escape only while the panel is open" red.
### Findings
none
### Done-when
- Round 1 finding 1 (date on the wrong side) — fixed: probe above; new test fails on the round 1 code.
- Round 1 finding 2 (vacuous refocus) — fixed: focus starts on a real "elsewhere" button, `not.toHaveFocus()` is
  asserted first; the focus deletion goes red.
- Round 1 finding 3 (listeners while closed) — fixed: the guard deletion goes red.
- `npx vitest run src/body src/runs src/summary src/wellness` at c550f734: 185 passed.
- Visual: these commits touch no baseline; every tape reading in `visual/fixtures/body.ts` carries all sites, so no
  side date differs from its header and the cell text is unchanged. Confirmed by reading, `make visual` not re-run.
- Other items as in round 1; `make check-task` is the implementer's.
### Observations
- Deleting only the effect cleanup (guard kept) still passes all 52 runs tests: after an open and a close, the stale
  keydown listener would refocus the button on any later Escape. The code is right today; a test that opens,
  closes, focuses elsewhere and presses Escape would pin it.
- Doc additions match `db-restore.sh` (a CronJob suspended before stays suspended; deleting the pod stops a running
  `pg_restore`).
### Not reviewed
`make visual` not re-run (reasoned from the fixture instead).
