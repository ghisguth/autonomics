# M5.37 — falsifier

## Round 1 — a96c07f8 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In scratch worktree `falsify-M5.37` I removed `<VersionPrefix>0.1.0</VersionPrefix>` from
`Directory.Build.props` (E1) and set `package.json` `"version"` to `"0.0.0"` (E2); I expected
`VersionShouldAgreeAcrossBuildPropsAssemblyAndPackageJson` to fail both times; both went red (exit 2), and
`Autonomics.AssemblyInfo.cs` emitted `1.0.0+<sha>` under E1.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Removed `<VersionPrefix>0.1.0</VersionPrefix>` in `Directory.Build.props`; ran `AppVersionTests` | Done-when 7 | caught: `VersionShouldAgreeAcrossBuildPropsAssemblyAndPackageJson` failed (`expected (null) should not be null or white space`, exit 2; `AssemblyInfo.cs` emitted `1.0.0+a96c07f8...`) |
| E2 | Set `src/Autonomics/ClientApp/package.json` line 4 to `"version": "0.0.0"`; ran `AppVersionTests` | Done-when 7 | caught: failed at line 28 (`packageVersion` should be `"0.1.0"` but was `"0.0.0"`, exit 2) |
| E3 | Passed `-p:VersionPrefix=1.0.0` to `dotnet test` so assembly disagreed with `Directory.Build.props` | Done-when 6 | caught: failed at line 26 (`AppVersion.Current was '1.0.0+a96c07f8...', expected '0.1.0' or '0.1.0+<sha>.'`, exit 2) |
| E4 | Passed `-p:IncludeSourceRevisionInInformationalVersion=false` to `dotnet test` | Done-when 1 | caught: `AssemblyInfo.cs` emitted `"0.1.0"` without revision and `AppVersionTests` passed `[+9/x0/?0]` |

### Findings
none

### Outside the change
none

### Done-when
- `Directory.Build.props` sets `<VersionPrefix>0.1.0</VersionPrefix>` (no `VersionSuffix`) — met:
  `Directory.Build.props:3` sets `<VersionPrefix>0.1.0</VersionPrefix>`; E4 confirmed `"0.1.0"` without revision and
  main tree `AssemblyInfo.cs:19` shows `"0.1.0+ff5b8c4ef17053e27ba59b8dcac4ab40640b3dd4"`.
- `package.json` line 4 and `package-lock.json` lines 3 and 9 set `"version": "0.1.0"` with no dependency changes —
  met: `git diff` touches only those 3 lines across both files (`package-lock.json` `4 +--`).
- `AppVersion.cs` doc comment and `docs/infra/DEPLOY.md` quote `0.1.0+<sha>` — met: `git diff` updates
  `AppVersion.cs:17` and `DEPLOY.md:157`; `git grep '1\.0\.0'` finds only dependency versions/licenses and the five
  untouched mocked SPA tests.
- `CHANGELOG.md` at repo root in Keep a Changelog format with one `0.1.0` Unreleased entry, covering features by area,
  known limits, and zero personal data — met: inspected in full; `14` hypotheses (`ANALYTICS.md:538`), `5`-year
  backfill (`GARMIN.md:313`), Green/Red Readiness Throttle (`PROJECT.md:74`), `MOCK=1` (`docker-compose.mock.yml:1`),
  RFC 2606 `site.env`/`site.local.env` (`DEPLOY.md:10-12`), and FIT SDK terms (`THIRD-PARTY-NOTICES.md:15-22`) all
  match repo docs; no personal data present.
- `README.md` links to `CHANGELOG.md` in Documentation table under `## Development` — met: `README.md:122` adds the
  link row.
- Agreement test in `src/Autonomics.Tests/AppVersionTests.cs` per Amendment items 1-2 — met: reads `VersionPrefix`
  via `FindRepoRoot()`, checks `AppVersion.Current` equals it or starts with `<version>+`, checks `package.json`
  `"version"` equals it; `CommitOf` examples kept minimal on `1.0.0`;
  `dotnet test --project src/Autonomics.Tests --filter-class '*AppVersionTests*'` passed `[+9/x0/?0]`.
- Falsifier experiments (Amendment item 3) — met: E1 (remove `VersionPrefix`) and E2 (`package.json` `"0.0.0"`) both
  failed in the scratch worktree, and `git status --porcelain` there is empty.
- SPA tests and visual baselines unchanged — met: `git diff --stat` lists only the 8 scoped files; no file under
  `ClientApp/src/` or `ClientApp/visual/` changed.
- `make check` then `make check-task` green — pending: `make check` claimed green; `make check-task` runs after GO.

### Observations
- `CHANGELOG.md:24` lists four of the six day tags (`illness, travel, race, fast`) without `e.g.` or
  `alcohol, injury`. Minor wording only; does not violate the brief.
- `AppVersionTests.cs` does not assert `package-lock.json` matches `Directory.Build.props`, matching Amendment item 1
  (which specifies `Directory.Build.props`, `AppVersion.Current`, and `package.json`).
- Main tree `src/Autonomics/obj/Debug/net11.0/Autonomics.AssemblyInfo.cs:19` holds `ff5b8c4e...` (BASE) from an
  incremental build before commit `a96c07f`; a fresh build in the scratch worktree embeds the current commit SHA
  (`a96c07f8...`).

### Not reviewed
- `make check` and `make check-task` were not re-run (outside falsifier scope / run after GO).
- Strongest alternative reading tested: a reader could expect `CHANGELOG.md` to enumerate all six day tags or
  `AppVersionTests` to check `package-lock.json`, neither of which Amendment item 1 nor the brief requires;
  `npm ls --depth=0` in the scratch worktree reports `autonomics@0.1.0`.
