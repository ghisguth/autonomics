# M4.35 — falsifier

## Round 1 — 1fcc3810 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M4.35` (detached at 1fcc3810) I replaced only the `JudgingInfo` effect cleanup
`return () => { removeEventListener ×2 };` in `RunGroupView.tsx` with `return undefined;` (one Edit) and ran
`npx vitest run src/runs/RunGroupView.test.tsx`; I expected the new case to go red; it did: 1 failed, 47 passed, the
failure is "stops listening for Escape once the panel was opened and closed again" at `toHaveFocus()` (focus moved to
the info button, the stale keydown handler). Restored with a second Edit: 48 passed; `git status --porcelain` empty.

### Findings
none

### Done-when
- Falsifier deletes only the cleanup return, the new case fails; restored, it passes — met: red 1/48 (only the new
  case), green 48/48 after restore, commands above.
- Honest `// passes-at-base:` reason — met: the comment sits on the line above `it(` (the `PASSES_AT_BASE` position
  in `tools/check.py`) and names this red proof (deleting only the cleanup return fails the case), which I reproduced.
- `make check` GREEN — taken from the claim; I re-ran `npx prettier --check` and `npx eslint` on the test file:
  both clean. Diff is one file, inside Scope; no production change.

### Observations
The case covers the keydown listener only; a stale pointerdown listener alone (keydown cleanup kept) would not be
caught. The brief asks for Escape or pointerdown, so this is informational.

### Not reviewed
none
