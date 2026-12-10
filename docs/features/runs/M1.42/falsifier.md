# M1.42 — falsifier

## Round 1 — 79b281d0 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I did five mutations in my worktree. (a) In `ExportMenu.tsx` `copyText`, I awaited the fetch before
`navigator.clipboard.write` (`const value = await text; const blob = Promise.resolve(new Blob([value]))`). That removes
the brief's Safari requirement that the write is "started synchronously in the click". I expected
"copies through a ClipboardItem that holds the promise of the body, started in the click" to go red. All 6 vitest tests
stayed green (`npx vitest run src/shell/ExportMenu.test.tsx`: 6 passed). (b) `MarkdownReport.Number(double)` rounding
changed to `ToEven`: the golden went red (`59.3` became `59.2`). (c) `Text` without `Flat`: the unit test went red.
(d) `Clock` truncating instead of rounding: 2 unit cases went red. (e) `ExportService` weekly computed with an empty
body list: the parity test went red on `weekly`. Every mutation has been reverted and the worktree is clean.
### Findings
1. The key line of the copy design is unproven. Nothing asserts that `clipboard.write` runs before the fetch settles,
   although the test name says "started in the click". Calling `write` only after the fetch resolves passes every
   test, which is exactly the Safari regression the brief guards against. Shown by mutation (a) above and
   `npx vitest run src/shell/ExportMenu.test.tsx` (6 passed). Smallest fix: in that test, make `fetch` return a
   deferred promise that stays unresolved, then click "Copy as Markdown". Assert `write` was called once while the
   fetch is still pending, then resolve it and check the blob text and the status.
### Done-when
- The failing example against `make deploy` is met. The curl of
  `/autonomics/api/export/markdown?from=2026-09-12&to=2026-12-10` gives HTTP/2 200 and
  `content-type: text/markdown; charset=utf-8`. Its
  `content-disposition: attachment; filename=autonomics-2026-09-12-2026-12-10.md` also carries `filename*=UTF-8''…`
  (the claim says so). The body starts `# Health & Fitness Progress Report`. A year-1899 range gives
  `400 application/problem+json`.
- ExportComponentTests (golden, headings, 400 theory on both URL shapes, 503, type and disposition) are met: 11/11 green
  in my worktree at HEAD. Mutations (b) and (e) went red as described above.
- Parity is met: `ExportService` resolved from the factory, compared with `JsonNode.DeepEquals` against 7 routes plus
  throttle today. Mutation (e) went red.
- MarkdownReportTests are met: 11/11 green. Mutations (c) and (d) went red.
- `ExportMenu.test.tsx` and `App.test.tsx` are met as written, with the gap in Finding 1.
- The API.md §6 row, the "Export contract (exists)" paragraph and the PROJECT.md F-405 note are met (diff read).
- `make check-task` is pending; it runs after GO.
### Observations
- The trigger icon is Lucide `FileDown`, but the brief says `Download`; the "Download Markdown" item uses `Download`.
- In the throttle 400 path, nothing tests the `to`-only year check: every year test puts both ends out of range. The
  shared code is correct.
- `package.json` adds `^2.2.4`; check that it follows the existing pinning style.
- Since this review, HEAD has moved to `d1fb3c2c` (`task(M1.45): note`, registry only); the code is identical.
### Not reviewed
I did not check that the header does not wrap at 375 px or on wider screens when the status text sits beside the
button (`sm:max-w-56`), because jsdom has no layout. I did not run the full vitest and C# suites (that is
`make check-task`).

## Round 2 — 82dd45f9 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I checked out 82dd45f9 in my worktree and re-applied the round 1 mutation. In `copyText`, it waits for
the fetch (`const value = await text`) before calling `navigator.clipboard.write`. I expected the ClipboardItem test to
go red, and it did: "copies through a ClipboardItem written in the click, before the fetch has answered" failed
(1 failed, 5 passed). I then mutated the new test's target once more: in `copy`, `await copyText(…)` became
`void copyText(…)`, so "Copied as Markdown" shows before the write finishes. The same test went red (1 failed,
5 passed). Both are reverted. Unmutated, `ExportMenu.test.tsx` and `App.test.tsx` give 22 passed, and the worktree is
clean.
### Findings
none
### Done-when
- Round 1 Finding 1 (the synchronous clipboard write was unproven) is fixed. The test keeps the fetch pending,
  asserts `write` was called once and no "Copied" status yet, then resolves the fetch and checks the status and the
  blob text. Both mutations above go red.
- The other items are unchanged since round 1 (`git diff 79b281d0..82dd45f9` touches only `ExportMenu.tsx` and
  `ExportMenu.test.tsx`); they stay met as recorded in round 1. `make check-task` is pending; it runs after GO.
### Observations
- The trigger icon is now Lucide `Download`, as the brief says (round 1 observation resolved).
- Still open from round 1: no 400 test where only `to` has an out-of-range year; the dependency range is `^2.2.4`.
### Not reviewed
The header layout at 375 px and wider (jsdom has no layout), and the full suites (that is `make check-task`).

## Round 3 — 4593c681 (re-check of round 2: the brief's Amendment items 1-4)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I checked out 4593c681 in my worktree and made two mutations. (a) I removed `disabled={pending}` from
both menu items and kept the trigger's `disabled`. I expected the pending test's item loop to be vacuous, because a
disabled trigger should keep the menu closed. Instead the test went red at `ExportMenu.test.tsx:121`
(`aria-disabled` not `true`, 1 failed, 8 passed), so the loop does reach the items. (b) In
`MarkdownReport.SessionColumns`, `seen[session.Date] = count` became `= 1`, so no `#2` or `#3` suffix is printed.
`RenderShouldTellStrengthColumnsApartAcrossYearsAndForSessionsOnTheSameDay` went red (1 of 12). Both are reverted.
Unmutated: ExportComponentTests pass 11 of 11 (golden included), and `npx vitest run src/shell/` passes 88. The
worktree is clean.
### Findings
none
### Done-when (Amendment)
- 1, outcome visible below sm: met. The wrapper has `max-sm:contents` and the status has
  `max-sm:order-last max-sm:basis-full`, with no `sr-only`; the 224 px truncation applies only from `sm:`. This is the
  pattern `SyncNowButton` and `FitIndexUpload` use in a `flex-wrap` header row. The vitest asserts the classes; the
  real layout is not checkable in jsdom.
- 2, disabled while a fetch is pending: met. The trigger and both items have `disabled={pending}` and `run` has a
  guard. The test checks that a second tap starts no second fetch, the trigger is disabled and the items have
  `aria-disabled`. Mutation (a) went red.
- 3, deferred revoke: met. `setTimeout(…, 1000)`. A fake-timer test asserts the URL is not revoked right after the
  click, is revoked after 1000 ms, and is revoked after the click.
- 4, strength columns: met. Columns are `yyyy-MM-dd` with ` #2`, ` #3` suffixes for further sessions on the same
  date. The golden is updated and the new unit test covers both cases. Mutation (b) went red.
- Earlier items are unchanged since round 2 except the golden's column header line, which is re-verified green.
### Observations
- The suffix form is `2026-12-07 #2` (date, space, hash). The brief says "suffix `#2`", so this reads as compliant.
- Main is now at 20fa94d0. The only change since 4593c681 is `docs/features/briefs/M1.43.md`, a workflow file, so
  no code moved.
### Not reviewed
The real header layout at 375 px and wider (jsdom has no layout), and the full suites (that is `make check-task`).
