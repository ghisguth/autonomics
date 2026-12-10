# M2.19 — falsifier

## Round 1 — 2958f410 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I made three mutations in my worktree. (1) I dropped the `isSuccess` guard so that `previous` is set to
`null` on every empty `latest`. I expected the 503 test to go red. It did, and so did two older tests ("does not
refresh anything on the first load" and "refreshes every synced resource when a run finishes between two reads"),
because the pending state now counts as "read and empty". (2) I deleted `previous.current = null`. I expected the
empty-then-finished StatusBar test to go red. It did: 0 calls instead of 8. (3) I put back `!previous` in place of
`previous === undefined` in `syncPolling.ts`. I expected the new `null` unit test and the StatusBar case to go red, and
both did. For the Makefile, I copied the new `dev-server` recipe into a script, with `sleep 600` standing in for
the API, and ran it from my worktree after `dotnet clean` of MockGarmin. /health answered after 3 s. The process
listening on :5299 is the recipe's direct child (`dotnet …/Autonomics.MockGarmin.dll`, its parent is the recipe's
bash), so `$!` is
the server. After SIGINT to the whole process group, after SIGTERM to the recipe's bash only, and after the foreground
command ended normally, `lsof -i :5299` was empty each time. I also ran the same experiment on the old recipe
(`dotnet run &` plus `kill $(jobs -p)`). With a warm build it freed :5299 as well, so on this machine the "child holds
:5299" defect did not reproduce. The new recipe is correct, but the evidence for that part is not discriminating.
### Findings
none
### Done-when
- Red test first in `syncPolling.test.ts`, plus the StatusBar cases: met. `red.txt` shows the `null`→finished unit
  test and the empty→finished StatusBar test failing at BASE. The `undefined`→finished test and the 503 test cannot
  fail at BASE because the behaviour there is unchanged. Mutations (1) and (3) show they guard the fix. At HEAD,
  `npx vitest run src/shell/` gives 92/92 passed.
- `make dev-server` after `dotnet clean` reaches /health, and :5299 is free after Ctrl-C or EXIT: met. The evidence is
  `health.txt`, `dev-server.txt` and `after-exit.txt`, and I reproduced it with the recipe body as described above.
- `make mock-garmin` still starts MockGarmin: met. The target is unchanged in the diff, and `mock-garmin.txt` shows
  /health ok.
- `make check`: reported green by the implementer. `make check-task`, the report and end-task come after this round.
### Observations
- The StatusBar "refreshes once" test uses `vi.waitFor(() => toHaveBeenCalledTimes(8))`. That passes the moment the
  count reaches 8, so a later duplicate invalidation (16) would not be caught. It could assert the count again after
  one more settle. Informational only.
- Scope: `git diff --stat f5e4f66` touches only the files the brief's Scope names, plus the evidence.
### Not reviewed
- I did not run the full `make dev-server`, including the API and Vite, myself. I used the recipe body with a stand-in
  for the API.
