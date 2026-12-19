# M4.75 — falsifier

## Round 1 — b564c5e7 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated each guard in `App.tsx`, `useOnlineStatus.ts`, and `vite.config.ts` in the scratch worktree;
I expected the targeted tests and builds to fail listing the exact defect; all 10 active mutations failed as expected,
the bug-class probe confirmed no interval starts on `visibilitychange` while offline, and the clean build produced 20
unique precache entries with all 98 Vitest files (1372 tests) green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped `!isFetchedAfterMount ||` on `App.tsx:51`, ran `OfflineWarmup.test.tsx` | fix: `App.tsx:51` | caught: 3/3 failed (called with `"2026-12-19"`) |
| E2 | Dropped `!isSuccess ||` on `App.tsx:51`, ran `OfflineWarmup.test.tsx` | Done-when 1, fix: `App.tsx:51` | caught: 2/3 failed (TypeError and 503 warmed) |
| E3 | Dropped `|| isBrowserOffline()` on `useOnlineStatus.ts:43`, ran `useOnlineStatus.test.ts` | Done-when 2, fix: `useOnlineStatus.ts:43` | caught: 1/9 failed (`fetch` called 2x offline) |
| E4 | Removed `syncRecheckTimer();` on `useOnlineStatus.ts:127`, ran `useOnlineStatus.test.ts` | Done-when 2, fix: `useOnlineStatus.ts:127` | caught: 1/9 failed (`fetch` called 1x, expected 2) |
| E5 | Reviewed `typeof navigator !== "undefined"` guard on `useOnlineStatus.ts:39` | fix: `useOnlineStatus.ts:39` | equivalent: `navigator` exists in jsdom/browser |
| E6 | Replaced `if (isBrowserOffline())` with `if (false)` on `useOnlineStatus.ts:87` | fix: `useOnlineStatus.ts:87` | caught: 1/9 failed (got `true`, expected `false`) |
| E7 | Removed `includeManifestIcons: false` on `vite.config.ts:122`, ran `npm run build` | Done-when 3, fix: `vite.config.ts:98`, `vite.config.ts:101`, `vite.config.ts:122` | caught: build failed (`icon-192.png, icon-512.png`) |
| E8 | Restored `webmanifest` in `globPatterns` on `vite.config.ts:139`, ran `npm run build` | Done-when 3, fix: `vite.config.ts:98`, `vite.config.ts:101`, `vite.config.ts:139` | caught: build failed (`manifest.webmanifest`) |
| E9 | Replaced double-quote count with `1` on `vite.config.ts:43`, ran `verifyPrecache.test.ts` | Done-when 4, fix: `vite.config.ts:43` | caught: 1/3 failed (`duplicates` missed `"a"`) |
| E10 | Replaced single-quote count with `1` on `vite.config.ts:46`, ran `verifyPrecache.test.ts` | Done-when 4, fix: `vite.config.ts:46` | caught: 1/3 failed (`duplicates` missed `"b"`, `"c"`) |
| E11 | Added `"assets/does-not-exist.js"` to `expected`, ran `npm run build` | gate: `verifyPrecacheCompleteness`, fix: `vite.config.ts:95`, `vite.config.ts:101` | caught: build failed (`missing from sw.js`) |
| E12 | Probed `subscribe`, `offline`, and `visibilitychange` while `navigator.onLine === false` | bug class: `useOnlineStatus.ts` | caught: 0 interval probes over 2x interval; 1 out-of-scope immediate `recheckServer()` on `visibilitychange` |
### Findings
none
### Outside the change
none
### Done-when
- `OfflineWarmup.test.tsx` covers TypeError reject, subsequent success, HTTP 503, and cold-start success — met:
  `npx vitest run src/offline/OfflineWarmup.test.tsx` passed 3/3 in the scratch worktree
- `useOnlineStatus.test.ts` covers 0 probes while `navigator.onLine === false` and resumed 60 s timer after `online`
  with failing probe — met: `npx vitest run src/offline/useOnlineStatus.test.ts` passed 9/9
- `npm run build` succeeds with `{ total: 20, unique: 20, dups: [] }` and all 5 required entries once — met: build
  printed `precache  20 entries (1146.97 KiB)`, node check returned 20 unique, 0 dups, count 1 for `icon-192.png`,
  `icon-512.png`, `apple-touch-icon.png`, `index.html`, and `manifest.webmanifest`
- `verifyPrecache.test.ts` covers double-, single-, and mixed-quote duplicates, missing entries, and clean manifest —
  met: `npx vitest run verifyPrecache.test.ts` passed 3/3 (`|build|` node project); full suite passed 98/98 (1372/1372)
- Red before -> Green after for all 3 test files — met: implementer reported 3 failing files at BASE (not re-run at
  BASE here); E1-E4 and E7-E10 reproduce the targeted failures
- Falsifier experiments on `App.tsx`, `useOnlineStatus.ts`, and `vite.config.ts` — met: E1-E4 and E7-E8 caught in
  scratch worktree (restored clean after)
- `make visual` green and grep over `visual/*.spec.ts` matches only `scenarios.spec.ts:69-88` — pending:
  `make check-task` runs `make visual`; grep matched `scenarios.spec.ts:69,70,81,88` only
- `make check` then `make check-task` green — pending: `make check-task` runs after falsifier GO
### Observations
- `OfflineWarmup.test.tsx` and `useOnlineStatus.test.ts` emit React `act(...)` warnings to stderr; `OfflineWarmup`
  takes ~2.2 s due to TanStack Query's default ~1 s retry delay.
- On an empty cache (first visit), `TimeZoneGate` resolves `/api/status` before mounting `OfflineWarmup`, so warmup
  waits up to 60 s for the next live `/api/status` success (matches brief and claim).
### Not reviewed
- Did not re-run the new tests on BASE commit `5acb8c71`; relied on E1-E4 and E9-E10 mutations against HEAD instead.
