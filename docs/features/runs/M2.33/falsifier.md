# M2.33 — falsifier

## Round 1 — e78d6d22 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In my scratch worktree `/private/tmp/autonomics/Autonomics/worktrees/falsify-M2.33` (lane HEAD e78d6d22,
`node_modules` linked from the main checkout) I dropped each clamp of `moveSelection` in `ThrottleStripView.tsx`,
then removed the `cursor-pointer` class and moved it onto `cellBase`. I expected each mutation to fail exactly the named
new test on its own assertion; that is what happened (E1-E4). Dropping both clamps at once showed no other key path can
see the defect (E5). The unmutated worktree passed 19/19 and both changed files lint clean.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Drop `Math.max(0, to)` at ThrottleStripView.tsx:126 | Done-when 1 | caught: clamp test red `got 0 times` |
| E2 | Drop `Math.min(days.length - 1, ...)` at :126 | Done-when 1 | caught: same test red on the ArrowRight half |
| E3 | Remove `cursor-pointer` from the button at :168 | Done-when 2 | caught: pointer test red; clamp stays green |
| E4 | Move the class to `cellBase` at :11 | bug class: cursor on wrong cells | caught: pointer red on the spans |
| E5 | Drop both clamps; run all of `src/throttle/` | bug class: Home and End paths | caught: only clamp test red |

E1/E2 ran `npx vitest run src/throttle/ThrottleStripView.test.tsx` (1 failed | 18 passed each; the failure is the
`toHaveBeenCalledTimes` assertion, with the `days[-1]` TypeError surfacing only as a post-run unhandled error, as
the brief diagnoses). E3's state has the className identical to Base, so it also reproduces the claimed red-first
`Tests 1 failed | 18 passed (19)` with the clamp test green, which is why its `// passes-at-base:` marker is right. E5
gives 1 failed | 63 passed (6 files): the Home/End and `ThrottleStrip.test.tsx` edge paths stay green with the clamps
gone, so the new unit test is the only guard. All mutations were restored; `git status --porcelain` empty.

### Findings
none

### Outside the change
none

### Done-when
- Item 1, clamp test with a fresh `vi.fn()`, called once per end with the clamped date, focus held — met: the test uses
	a local `const select = vi.fn()` (module-spy trap avoided) and asserts `toHaveBeenCalledTimes(1)` plus `toHaveFocus()`
	at both ends; E1/E2 fail it on the assertion itself, E5 shows it is the only guard; green at HEAD:
	`npx vitest run src/throttle/ThrottleStripView.test.tsx` → `Tests 19 passed (19)`.
- Item 2, `cursor-pointer` on the Condition `<button>` at :168 only, test pins presence and absence — met: at lane
	HEAD `grep -n 'cursor-pointer' src/Autonomics/ClientApp/src/throttle/ThrottleStripView.tsx` prints `168:` (exit 0);
	`cellBase` :11 and `cellClass` :65 carry none; E3/E4 fail the new test when the class is removed or moved.
- Item 3, red first at Base — met: E3 reproduces `Tests 1 failed | 18 passed (19)` (pointer red, clamp green) with the
	className identical to Base; the component diff vs BASE is that one line, so the clamp test green at HEAD is its
	green at Base, matching the implementer's claim.
- Item 4, falsifier experiments (1)-(3) in the scratch worktree — met: E1-E5 above, all in
	`/private/tmp/autonomics/Autonomics/worktrees/falsify-M2.33`, all `caught:`; worktree restored and removed after
	this round.
- Item 5, `make visual` green with no shot changed — met: implementer's run at HEAD reports exit 0,
	`86 passed, 26 skipped, 0 failed`; `git diff --name-only BASE..HEAD` lists only the two in-scope files (no
	`visual/baselines` or spec change) and the only delta is the OS hover cursor, which screenshots do not render.
	Not re-run here (see Not reviewed).
- Item 6, `make check` then `make check-task` green — met: implementer's `make check` GREEN at HEAD; the diff is two SPA
	files (no C#, no gate config, no suppression), and I re-ran the gates those files can move myself: vitest 19/19 and
	`npx eslint` on both files (clean). `make check-task`: pending (runs after the GO).

### Observations
none

### Not reviewed
- `make visual` and `make check` were not re-run in the scratch worktree within the round cap (cold C# build, pinned
	Playwright container); relied on the implementer's HEAD runs plus the diff-scope proof (two SPA files, no baselines,
	no C#, no gate config) and my re-run of the SPA gates (vitest, eslint).
