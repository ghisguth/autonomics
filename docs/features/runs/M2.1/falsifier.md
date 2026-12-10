# M2.1 — falsifier

## Round 1 — 9221d12 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** In my worktree (9221d12) I added two throwaway tests and ran mutations. (1) In `refresh` mode, the stub
answers the first `api-get` with 401 (the POC's access token has expired) and is ready to answer `di-refresh` and a
second `api-get` with 200. I expected the probe to try the refresh, as garminconnect does on a 401
(`client.py:1164-1166`) and on a token near expiry (`:1149`, `:996-1014`). It sent one request and printed
`verdict=REJECTED at=api-get`, so it never tried `di-refresh`. (2) The stub answers `sso-login` with an HTML 403 whose
`<title>` holds `dev@example.com`. I expected the e-mail to be withheld. The evidence printed
`title='Account dev@example.com locked'`. (3) Mutations: these went red: a second SSO POST after a failed login (6
tests), stopping the DI exchange on a 400 (3), dropping the MFA method (1), dropping the refresh's client id from the
JWT (1). These survived (all tests green): the HttpClient timeout set to 300 s, the request version set to HTTP/2,
the refresh `Accept` set to `*/*`, and removing the runner's empty-`ClientId` check.

### Findings
1. `refresh` mode cannot produce refresh evidence when the POC's access token has expired, and that is the usual case:
   the token file is whatever the POC's last run saved. `ApiAndRefreshAsync` stops at the first `api-get` 401
   (`ProbeRunner.cs`, `first.Outcome != Success` → return), and `RefreshShouldStopAtARejectedApiCallAsync` locks this
   behaviour in. The table then reads `refresh REJECTED` as "the POC token is stale". But an expired access token is
   not an expired refresh token, and the row "login BLOCKED, refresh GO" (the sidecar-or-import branch) needs exactly
   this evidence. This holds even though the brief prescribes the order: the brief's Goal ("tries … the DI OAuth2
   exchange and refresh") fails in the most likely case, so this is a TASK NO-GO. Shown by experiment 1 above.
   Smallest fix: in `refresh` mode, record a 401/403-JSON first `api-get` and still run `di-refresh` and the second
   `api-get`, as garminconnect does. Another option is to skip the first `api-get` when the file's JWT `exp` is in the
   past. Either way, update the stop test and the table row so that `refresh REJECTED` means `di-refresh` was rejected.
2. The e-mail (or any other text) reaches stdout through `title=`. `ProbeResponse.Title` only maps non-printables to
   `?` and cuts to 60. GARMIN.md §1.1 and the runner's banner promise the user that the e-mail is "never printed",
   and the brief lists the e-mail as never printed. Shown by experiment 2 (an HTML 403 with the e-mail in `<title>`).
   Smallest fix: print the title only when it matches a conservative pattern (for example
   `^[A-Za-z0-9 .,:!|()?-]{1,60}$`, no `@`) and print `title=other` otherwise. Pin it with a test that puts
   `dev@example.com` in a title.

### Done-when
- `make -n MODE=login garmin-probe` — met. Output: mkdir, `dotnet publish … /p:UseAppHost=false`,
  `docker run --rm -it -v …:/probe:ro mcr.microsoft.com/dotnet/aspnet:11.0 dotnet /probe/…dll login`.
  `MODE=refresh TOKENS=$HOME/x.json` adds `-v "…/x.json:/tokens/tokens.json:ro"`. `TOKENS=/tmp/x.json` exits 2, no MODE
  exits 2, refresh without TOKENS exits 2.
- `MobileSsoLoginTests` — met: URL, query, JSON keys, UA, all six outcomes, MFA method. "Same cookie container" is
  structural: the runner makes one client over the one DI handler, and the handler-factory test pins cookies on.
- `DiTokenClientTests` — met. The 400-moves-on mutation and the 429-stops mutation both went red, the form, Basic and
  service_url are asserted, the old refresh token is kept, and the lifetimes are exp − iat.
- `ProbeRunnerTests` — met as written: the sentinels flow through the requests (asserted) and are absent from stdout.
  The non-TTY, declined-yes and malformed-JSON cases each exit 1 with zero requests.
- `git grep -n -i -E 'mobile/api/login|diauth' -- src` — met: prints nothing.
- GARMIN.md §1.1: commands, table, result slot; `Two strategies rely` is gone — met. Finding 1 means the table row
  "`refresh` REJECTED → the POC token is stale" must change.
- The falsifier used tests and `make -n` only — met. `make check` was claimed green, and `make check-task` has not run
  (it runs after GO).
- User run and result slot — pending by design (the user's step).
- The Goal, read strongly ("tries … refresh"): NOT met in the expected case (Finding 1).

### Observations
- These mutation survivors break no Done-when item but are cheap to pin: the 30 s timeout, HTTP/1.1
  (`RecordedRequest` does not record `request.Version`), the refresh `Accept: application/json`, and the runner's
  empty-`ClientId` refusal.
- GARMIN.md §1.1 says "Steps, one request each", but `di-exchange` can send up to four requests (one per client id).
- The console logger writes to stdout, so `ProbeHostedService`'s `LogError` line (exception type only) and any
  `Microsoft.*` Warning (the `AddFilter("Microsoft", Warning)` copied from the Seeder) would land on stdout outside
  the evidence block. The brief asks for logging "always at Error" and for "the host writes nothing to stdout". The
  options are `LogToStandardErrorThreshold = Trace` or dropping the Warning filter.
- Unlike garminconnect's sessionless `requests.post` (`client.py:884`), the DI exchange and refresh share the SSO
  cookie container, so cookies scoped to `.garmin.com` would reach `diauth`. The brief allows this (one handler), but
  it is a difference from the POC worth one sentence in §1.1.
- `TOKENS` outside `$HOME` is refused in `login` mode too, even though it is not used there (the implementer
  disclosed this).

### Not reviewed
`dotnet publish` and the image run, which are never executed by an agent. `ConsoleTerminal`'s no-echo was reviewed by
reading only: `ReadKey(intercept: true)`, and no test reaches a real console.

## Round 2 — 7960a4b (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied both round 1 experiments as mutations of the fix, in my worktree at 7960a4b. Setting
`refresh` mode back to `tolerateExpiredAccess: false` turned two tests red
(`RefreshShouldStillRefreshWhenTheStoredAccessTokenIsRejectedAsync`, `RefreshShouldReportARejectedRefreshAsync`).
Tolerating any first-call failure, not only Rejected, turned `RefreshShouldStopWhenTheApiCallIsBlockedAsync` red.
Allowing `@` in the title pattern turned `ATitleWithAnEmailShouldNeverBePrintedAsync` red, and so did printing any
non-empty title. Setting login mode to `tolerateExpiredAccess: true` survived (53 green). So did reverting the console
logger to stdout.

### Findings
none blocking.

### Done-when
- Round 1 Finding 1 (refresh evidence with an expired stored access token): fixed. A Rejected first `api-get` is
  recorded and `di-refresh` plus the second `api-get` run; Blocked or RateLimited still stop. The tests pin both, and
  the GARMIN.md row now reads "REJECTED at `di-refresh`" → "the POC refresh token is stale".
- Round 1 Finding 2 (e-mail through `title=`): fixed. A title is printed only if it matches
  `^[A-Za-z0-9 .,:!?()_-]{1,60}$`, else `other`, and a test pins the e-mail case.
- All other items are unchanged from round 1 (met). The user's run and the `**Result:**` slot are pending by design.

### Observations
- The claim "login mode still stops at the first failing step" has no test of its own: mutation J
  (`tolerateExpiredAccess: true` in `LoginModeAsync`) leaves all 53 tests green. One test where login mode's first
  `api-get` gets a 401 and the stub then has 2 requests would pin it.
- The logger-to-stderr change has no test (mutation O survived). It is low risk, because only the exception type is
  ever logged.
- The new title pattern has no `|` and caps at 60 characters, so Cloudflare's usual block titles ("Attention
  Required! | Cloudflare", "Access denied | … used Cloudflare to restrict access") now print as `title='other'`. The
  evidence survives through `server=` and `cf-mitigated=`. Adding `|` and cutting to 60 before matching would keep
  more of it.
- GARMIN.md: the "Steps, one request each …" sentence is now long and nests two parentheticals. It is wording only.

### Not reviewed
none beyond round 1's list (the publish and the image run, and `ConsoleTerminal` by reading only).

## Round 3 — 1743a81 (re-check of round 2, after the user's probe run; BASE 993835b)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I treated the user's two evidence blocks as the test oracle and checked every claim in the GARMIN.md
§1.1 Result slot against them, to falsify the slot. Verdicts: both `verdict=GO at=api-get`, matched. Steps: refresh is
api-get, di-refresh, api-get, and login is sso-login `MFA_REQUIRED`, mfa-verify `SUCCESSFUL`, di-exchange, api-get,
di-refresh, api-get, matched. Every line has `server=cloudflare` and `cf-mitigated=-`, and there is no 429, matched.
`client=GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2 tried=1` on all three DI lines, matched. `new-refresh=yes` on all
three, matched. `refresh-lifetime-s=opaque` on all three, matched. `access-lifetime-s` is 78675, 102307 and 77120,
which is 21.4 to 28.4 h, inside "77120 to 102307", matched. Only the post-MFA exchange adds `mfa_token` and
`mfa_expiration_timestamp(_millis)`, matched. `openssl=0x30500050` is 3.5, and the os is linux-arm64, matched. The
shared public IP is "yes", matched. I found no mismatch. CODE check:
`git diff --stat 7960a4b..HEAD -- tools/Autonomics.GarminProbe tools/Autonomics.GarminProbe.Tests Makefile src` is
empty. Since the restart, `git diff --stat 993835b..HEAD -- . ':!docs/features'` shows only
`docs/architecture/GARMIN.md`. The other code in `7960a4b..HEAD` (`tools/arg.py`, `tools/poc_parity*`) belongs to
M1.23 and the arg.py retitle commits, not M2.1.

### Findings
none blocking.

### Done-when
- The last item (the user's run; the Result slot and the report quote the verdict lines): met. The user ran refresh
  and then login. The report quotes `verdict=GO at=api-get` for both. The slot states "Both verdicts GO" with each
  mode's step list, and every fact in it matches the evidence (above).
- Decision and follow-up: the slot names the decision (pure C#, DI-OAuth2, no sidecar, no token import, the user on
  2026-12-10) and the follow-up row M2.14. `registry.yaml:1153` has M2.14 (T0 docs, `depends_on: [M2.1]`, ready).
- The report lists the pre-park commits: eb73029, a662a55, 00f7c70, 3ea1a7a, 9221d12, 628230f, 7960a4b and b2151bb.
  That covers every M2.1 code and docs commit; 3b4ca01 is the registry's own commit.
- All other items: unchanged since round 2 (met).

### Observations
- The slot paraphrases the verdicts and does not quote the literal line. Adding `verdict=GO at=api-get` (both modes)
  would make it a quote, as the brief worded it.
- "Its lifetime is opaque" is true of the token (not a JWT with exp/iat). However, the DI response does carry
  `refresh_token_expires_in` (and `expires_in`) on all three DI lines. So M2.3 can learn the refresh lifetime from the
  response and need not infer Expired only from a rejected refresh. That fact belongs to M2.3 or M2.14, not to this
  slot's correctness.
- The evidence file holds no e-mail, token, name or IP. Nothing personal went into GARMIN.md.

### Not reviewed
I did not check the redaction of the user's raw terminal output, because I only saw the pasted evidence file.
