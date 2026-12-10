# M0.25 — falsifier

## Round 1 — c5edb447 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I made four mutations of `src/Autonomics/Program.cs` in my worktree and ran the SpaCaching class
each time. First I removed the options from `MapFallbackToFile`: `/autonomics/` and `/autonomics/wellness` went red
(2 of 5). Second I renamed the `/assets` prefix to `/assetz`: the immutable-asset test went red (1 of 5). Third I
applied the immutable rule to every non-index file: the robots.txt/API guard went red (1 of 5). Fourth I restored
BASE `Program.cs`: 4 of 5 failed (index x3, asset), the same as the claim. With HEAD restored, 5 of 5 passed. A
throwaway probe test showed that a conditional GET with `If-None-Match` returns 304 with the same Cache-Control for
`/`, `/wellness` and the asset, and so does HEAD. `favicon.svg` got no Cache-Control. `/assets/missing.js` is a 404
without the header. Each mutation failed the test it should have failed.
### Findings
none
### Done-when
- Red component test first, through the `/autonomics` path base — met: at BASE `Program.cs`,
  `dotnet test … -- --filter-class '*SpaCaching*'` gave total 5, failed 4. At HEAD, total 5, failed 0.
  - `/autonomics/` and `/autonomics/wellness` are `no-cache` (also `/autonomics/index.html`) — met, asserted exactly.
  - `/autonomics/assets/index-abc123.js` is `public, max-age=31536000, immutable` — met, asserted exactly.
  - `/autonomics/api/nope` stays 404 with no Cache-Control — met (asserts status and a null header).
  - The test uses a temporary `wwwroot` under `Path.GetTempPath()` through `UseWebRoot` and deletes it in
    `Dispose`. It never writes into the repository: the lane and worktree `git status` were clean after the runs.
- ARCHITECTURE.md states the caching rule in one line — met: the `src/Autonomics` row in the project table.
- `make check`, `make check-task`, report, `make end-task` — left to the implementer after this verdict.
- Scope — met: `git diff --stat ee59b38d..HEAD` touches only Program.cs, the new test class and ARCHITECTURE.md.
  The factory, ClientApp, deploy/ and Directory.Packages.props are untouched, and no middleware touches API
  responses.
### Observations
- The API guard asserts a 404 status but not the ProblemDetails content type. The route is unchanged, so this is
  informational only.
- The rule keys on the file name `index.html` anywhere, not only at the web root. That is harmless for a Vite build.
### Not reviewed
none
