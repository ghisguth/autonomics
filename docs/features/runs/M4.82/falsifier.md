# M4.82 — falsifier

## Round 1 — 211e6b33 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I changed the denominator selector of the "5xx share" stat from `job="$job"` to `exported_job="$job"`
(the pre-honor label, which matches nothing once honor_labels ships); I expected
`test_every_prometheus_expression_filters_on_the_job_variable` to go red; all 5 GrafanaDashboardTests stayed green
(escaped). Removing the AddMeter line, dropping the prod-local generator, setting a rate panel's interval to 1m and
pointing a single-selector query at another job each went red in a named test.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Removed `.AddMeter("Npgsql")` from `HostingExtensions.cs`, ran NpgsqlMetricsTests (MTP `--filter-class`) | fix: HostingExtensions.cs:101 | caught: `ConfigureOpenTelemetryShouldExportInstrumentsOfTheNpgsqlMeter` failed, "should contain" (exit 2) |
| E2 | Deleted the `grafana-dashboards-autonomics` generator from `deploy/kustomize/prod-local/kustomization.yaml`, ran all of `test_manifests` | Done-when 4 | caught: `test_both_overlays_generate_the_dashboard_configmap_from_the_file` FAIL (149 run, 1 failure) |
| E3 | Requests/s expr `job="$job"` changed to `job="autonomics/other"` | Done-when 4 | caught: `test_every_prometheus_expression_filters_on_the_job_variable` FAIL, "Requests/s" |
| E4 | 5xx share denominator selector `job="$job"` changed to `exported_job="$job"` (numerator kept) | Done-when 4 | escaped: GrafanaDashboardTests 5 OK; the regex `job=~?"\$job"` is searched once per expression, has no left boundary (`exported_job=` matches) and never looks at a second selector |
| E5 | Removed `"interval"` from the Requests/s panel (at 7837113c) | fix: autonomics.json:172 | caught: `test_rate_panels_use_a_min_interval_of_one_minute` FAIL, "Requests/s" |
| E6 | Set the "Commands / s" panel interval from 4m to 1m (at 211e6b33) | fix: autonomics.json:1525 | caught: `test_rate_panels_use_a_min_interval_of_four_minutes` FAIL, "1 not greater than or equal to 4 : Commands / s" |
| E7 | POST to Grafana `/api/ds/query`, `count_over_time(up{job="prometheus"}[$__rate_interval])`, intervalMs 60000 vs 240000 | fix: autonomics.json:1525 | caught: Grafana expanded `$__rate_interval` to 1m15s at a 1m interval and 4m15s at 4m: 4m is needed, the 1m commit was wrong and 211e6b33 fixes it |
| E8 | `kubectl kustomize --load-restrictor LoadRestrictionsNone deploy/kustomize/prod`, compared the key with the file | Done-when 3 | caught: one ConfigMap `grafana-dashboards-autonomics` in `observability`, `autonomics.json` byte-equal: True |
| E9 | Ran the architect's query checker (no `--pre-honor`) on the HEAD JSON | Done-when 1 | caught: `bad: 6`, all six the Database panels (db_client_*), 28 OK, as claimed |
| E10 | Read the Npgsql 11.0.0 dll's UTF-16 strings for meter and instrument names | Done-when 5 | caught: `Npgsql`, `db.client.operation.duration`, `.failed`, `db.client.connection.count`, `.max`, `db.client.connection.npgsql.pending_requests`, `db.client.connection.pool.name`, `db.client.connection.state` all present |
### Findings
1. The job-filter test cannot see an unfiltered or wrongly filtered selector when an expression has more than one, nor
   `exported_job` in place of `job` (11 of the dashboard's expressions have two or more selectors; 39 selectors in
   all) — E4: change the 5xx share denominator to `exported_job="$job"`, then run
   `../../.venv/bin/python -m unittest test_manifests.GrafanaDashboardTests` from `tools/tests`: OK — smallest fix:
   assert per selector, e.g. every `re.findall(r'[a-z_:]+\{[^}]*\}', expr)` must match
   `(?<![\w])job=~?"\$job"`. The JSON itself is right today (my per-selector scan: 39 selectors, 0 unfiltered).
2. Done-when 2 says delete the draft afterwards; `GET /api/dashboards/uid/autonomics-draft` still answers 200 —
   smallest fix: delete it (or re-post for the 4m revision, re-shoot, then delete) and say so in the hand-back.
### Outside the change
none
### Done-when
- Query checker `bad: 0` (Database panels the allowed exception) — met: E9, `bad: 6`, all six db_client_* panels.
- Draft posted, screenshotted at 1920 and 1280, then deleted — NOT met: the draft uid still exists (finding 2); the
  scratchpad shots predate the 4m interval commit.
- kustomize prints the ConfigMap, key byte-equal — met: E8.
- Tests in `test_manifests.py` — NOT met for "every Prometheus expression filters on the job" (finding 1, E4); the
  overlay, uid/datasource and default-job tests are met (E2, E3).
- C# test red at Base proves the Npgsql meter — met: E1.
- Falsifier experiment, named test red — met: E2, E3, E6.
- `make visual` none, `make check`, `make check-task` — pending: check-task after the fix.
### Observations
- `test_prod_local_kustomization_merges_both_site_files` now filters to generators with `envs`, so nothing pins the
  full generator list of prod-local any more; a stray `files:` generator would pass. Informational.
- The Overview stats use `[$__range]`, not `$__rate_interval` (an average over the picked range); defensible for a
  stat, and the 4m interval on those panels has no effect.
- Brief says `severity`; the logs panels filter on Loki's `level` label, which the checker found populated.
### Not reviewed
- The 1280 screenshot; the 1920 one (scratchpad, pre-4m) shows no identifier beyond in-cluster service names.
- Panel layout of the 4m revision in Grafana (not re-rendered).

## Round 2 — 486cb075 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied E4 at 486cb075: the 5xx share denominator selector set to `exported_job="$job"`, numerator
kept; I expected `test_every_prometheus_expression_filters_on_the_job_variable` to go red; it failed on that selector
("Regex didn't match ... exported_job"). Dropping the job matcher from that selector also went red.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E11 | Round 1's E4 again: 5xx share denominator `job="$job"` changed to `exported_job="$job"` | Done-when 4 | caught: `test_every_prometheus_expression_filters_on_the_job_variable` FAIL on the `exported_job` selector |
| E12 | 5xx share denominator selector with no job matcher at all (numerator kept) | Done-when 4 | caught: `test_every_prometheus_expression_filters_on_the_job_variable` FAIL (5 run, 1 failure) |
| E13 | Fetched the Grafana draft `autonomics-draft` (read only), compared every panel's title, interval and exprs with the HEAD file | Done-when 2 | caught: equal (draft version 6), so the 23:23 screenshots show the 4m revision |
### Findings
none
### Outside the change
none
### Done-when
- Query checker `bad: 0` (Database panels the allowed exception) — met: round 1 E9, `bad: 6`, all six db_client_*
  panels; 486cb075 changes only a test, so the JSON is the one checked.
- Draft posted, screenshotted at 1920 and 1280 — met: E13 (draft equals HEAD JSON); I opened both scratchpad shots,
  no panel overflows, Database panels show n/a (allowed), latency panels blank for want of user traffic, "Warnings and
  errors" shows No data (none logged). The delete is deferred to the architect on the coordinator's instruction, relayed
  by the implementer; the brief is not amended.
- kustomize prints the ConfigMap, key byte-equal — met: round 1 E8 (no deploy or JSON change since).
- Tests in `test_manifests.py` — met: E2, E3, E6, E11, E12.
- C# test red at Base proves the Npgsql meter — met: round 1 E1.
- Falsifier experiment, named test red — met: E2, E11.
- `make visual` none, `make check`, `make check-task` — pending: check-task.
### Observations
- At 1280 wide two panel titles are cut ("Exceptions/min", "Failed commands and pending requests") and the instance
  legends are truncated; readable, informational.
- The draft dashboard deletion is still open; the brief's Done-when 2 says delete it.
- Round 1 observations stand (generator filter on `envs`, `[$__range]` in stats, `level` label).
### Not reviewed
- Grafana's rendering after the owner's latest observability deploy (honor_labels live) beyond round 1's checker run.

## Round 3 — 1ad4bc08 (re-check of round 2)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** I removed `"interval": "1m"` from the "Log lines per minute by level" panel; I expected a
GrafanaDashboardTests test to go red; all 150 tests of `test_manifests` stayed green (escaped). Blanking the Route
field's `(SPA and static files)` mapping and noValue also left all 5 GrafanaDashboardTests green (escaped).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E14 | Removed `"interval": "1m"` from the log-rate panel | fix: autonomics.json:2404 | escaped: `test_manifests` 150 OK; no test reads a Loki panel's interval |
| E15 | Route field override: noValue set to `n/a`, the `""` mapping text set to `""` | fix: autonomics.json:792-801 | escaped: GrafanaDashboardTests 5 OK; no test reads the routes table's field config |
| E16 | Query checker (no `--pre-honor`) on the 1ad4bc08 JSON | Done-when 1 | caught: `bad: 6`, all six the Database panels (Commands / s, Command p95 duration, Connections by pool x2, Failures and queue x2) |
| E17 | Opened the new 1280 shot (last 1h) | Done-when 2 | caught: the routes table shows `(SPA and static files)` with a rate and p95; sparse points visible on latency and status-code panels; log bars per level; no overflow |
### Findings
1. The log panel is titled "per minute" but counts per `$__interval`: `"interval": "1m"` is only a floor, so at a
   range where range / panel width exceeds a minute (about 10 h and up on a 600 px panel; 24 h gives a 2 m bucket)
   each bar is a multi-minute count under a per-minute title — `sum by (level) (count_over_time(...[$__interval]))`
   at autonomics.json:2397 — smallest fix: `rate(...[$__interval]) * 60` inside the same `sum by (level)` (per
   minute at any interval), and a GrafanaDashboardTests assertion that pins it.
2. The round's four fixes are unpinned: E14 and E15 escape every test (and the colour override, showPoints and
   spanNulls changes likewise) — smallest fix: one test that asserts the log panel's per-minute expression or interval
   and the Route field's `(SPA and static files)` mapping and noValue.
### Outside the change
none
### Done-when
- Query checker `bad: 0` (Database panels the allowed exception) — met: E16, `bad: 6`, Database only.
- Draft posted, screenshotted at 1920 and 1280 — met: E17 and the architect's re-post; deletion deferred as round 2
  records.
- kustomize prints the ConfigMap, key byte-equal — met: round 1 E8 (only the JSON content changed; the generator reads
  the file).
- Tests in `test_manifests.py` — met: round 2 E11, E12 (the job, uid, datasource, overlay and interval tests are
  unchanged and green).
- C# test red at Base proves the Npgsql meter — met: round 1 E1.
- Falsifier experiment, named test red — met: round 2 E11; this round's E14 and E15 escaped (findings 1 and 2).
- `make visual` none, `make check`, `make check-task` — pending: check-task.
### Observations
- The WARN colour override matches only `WARN`; a `WARNING` level would take the palette colour.
### Not reviewed
- The 1920 shot of this revision (the 1280 one opened).

## Round 4 — bfc78a80 (re-check of round 3)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied E14 (removed the log panel's `"interval": "1m"`) and E15 (blanked the Route mapping
text); I expected the two new GrafanaDashboardTests to go red; `test_log_rate_panel_counts_per_minute_at_any_range`
errored (KeyError 'interval') and `test_routes_table_names_the_empty_route` failed. Putting the log query back to
`count_over_time` also went red.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E18 | E14 again: removed `"interval": "1m"` from the log-rate panel | fix: autonomics.json:2404 | caught: `test_log_rate_panel_counts_per_minute_at_any_range` ERROR, KeyError 'interval' (7 run) |
| E19 | Log query reverted to `sum by (level) (count_over_time(...[$__interval]))` (round 3 finding 1) | fix: autonomics.json:2398 | caught: `test_log_rate_panel_counts_per_minute_at_any_range` FAIL |
| E20 | E15 again: Route mapping text for `""` set to `""` | fix: autonomics.json:792-801 | caught: `test_routes_table_names_the_empty_route` FAIL |
| E21 | Query checker (no `--pre-honor`) on the bfc78a80 JSON | Done-when 1 | caught: `bad: 6`, Database panels only; "Log lines per minute by level" OK with 2 series |
| E22 | Opened the re-shot 1920 screenshot (23:33, this HEAD) | Done-when 2 | caught: log bars per level, `(SPA and static files)` row named, Database n/a (allowed), no overflow |
### Findings
none
### Outside the change
none
### Done-when
- Query checker `bad: 0` (Database panels the allowed exception) — met: E21, `bad: 6`, Database only.
- Draft posted, screenshotted at 1920 and 1280 — met: E22 and round 3 E17; deletion deferred as round 2 records.
- kustomize prints the ConfigMap, key byte-equal — met: round 1 E8 (generator unchanged; it reads the file).
- Tests in `test_manifests.py` — met: round 2 E11, E12; E18 to E20 for the new tests.
- C# test red at Base proves the Npgsql meter — met: round 1 E1.
- Falsifier experiment, named test red — met: E18, E20, round 2 E11.
- `make visual` none, `make check`, `make check-task` — pending: check-task.
### Observations
- The routes table rates are the last `$__rate_interval` window, so in a quiet minute every row reads 0.000 req/s
  while the Requests/s stat (over `$__range`) reads 0.02; a `$__range` table would rank routes over the picked range.
- The colour overrides use unanchored `byRegexp`; harmless with today's level values.
### Not reviewed
- The draft's 1280 shot at this exact HEAD (round 3's 1280 shot predates the per-minute query).

## Round 5 — f0518646 (re-check of round 4)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I changed the routes table's Requests / s query (refId B) from `[$__range]` back to
`[$__rate_interval]`; I expected `test_routes_table_summarises_the_selected_range` to go red; it failed. Deleting
the `filterByValue` transformation also made it fail.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E23 | Routes table refId B window `[$__range]` changed to `[$__rate_interval]` | fix: autonomics.json:1005 | caught: `test_routes_table_summarises_the_selected_range` FAIL (8 run, 1 failure) |
| E24 | Deleted the `filterByValue` transformation (Requests > 0) | fix: autonomics.json:966-983 | caught: `test_routes_table_summarises_the_selected_range` FAIL, "routes without requests are hidden" |
| E25 | Query checker (no `--pre-honor`) on the f0518646 JSON | Done-when 1 | caught: `bad: 6`, Database panels only; the four "Routes (selected range)" queries OK (20, 20, 17, 20 series) |
| E26 | Opened the re-shot 1280 shot (23:36, this HEAD) | Done-when 2 | caught: table sorted by Requests (13, 10, 6 ...), `(SPA and static files)` named, p95 coloured, nothing overflows |
### Findings
none
### Outside the change
none
### Done-when
- Query checker `bad: 0` (Database panels the allowed exception) — met: E25, `bad: 6`, Database only.
- Draft posted, screenshotted at 1920 and 1280 — met: E26 and round 4 E22; deletion deferred as round 2 records.
- kustomize prints the ConfigMap, key byte-equal — met: round 1 E8 (generator unchanged; it reads the file).
- Tests in `test_manifests.py` — met: round 2 E11, E12; round 4 E18 to E20; E23, E24.
- C# test red at Base proves the Npgsql meter — met: round 1 E1.
- Falsifier experiment, named test red — met: E23, E24, round 2 E11.
- `make visual` none, `make check`, `make check-task` — pending: check-task.
### Observations
- The table panel keeps `"interval": "4m"`; with instant `[$__range]` queries it has no effect.
### Not reviewed
- The 1920 shot of this HEAD (the 1280 one opened).

## Round 6 — f0518646 (re-check of round 5)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I deleted the routes table's `filterByValue` transformation at f0518646 (the commit only splits one
assertion in two lines); I expected `test_routes_table_summarises_the_selected_range` to go red; it failed, and with
the file restored all 8 GrafanaDashboardTests pass.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E27 | Deleted the `filterByValue` transformation at f0518646 | fix: test_manifests.py:1326-1327 | caught: `test_routes_table_summarises_the_selected_range` FAIL (8 run, 1 failure); restored: 8 OK |
### Findings
none
### Outside the change
none
### Done-when
- Query checker `bad: 0` (Database panels the allowed exception) — met: round 5 E25 (JSON unchanged since).
- Draft posted, screenshotted at 1920 and 1280 — met: round 5 E26; deletion deferred as round 2 records.
- kustomize prints the ConfigMap, key byte-equal — met: round 1 E8 (generator unchanged).
- Tests in `test_manifests.py` — met: E27, round 5 E23, round 2 E11, E12.
- C# test red at Base proves the Npgsql meter — met: round 1 E1.
- Falsifier experiment, named test red — met: E27, round 5 E23.
- `make visual` none, `make check`, `make check-task` — pending: check-task.
### Observations
none
### Not reviewed
none

## Round 7 — 60ac2dc9 (re-check of round 6)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I deleted the prod profile's `remove /deploy/kubectl/defaultNamespace` patch in the scratch
worktree; I expected the new Python test and the C# profile pin to go red; both failed, and with the file restored
both pass.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E28 | Deleted the remove patch, ran `test_prod_profile_drops_the_default_namespace_and_every_prod_object_names_its_own` | fix: skaffold-autonomics.yaml:66-67 | caught: FAIL, `['/deploy/kubectl/defaultNamespace'] != []`; restored: OK |
| E29 | Same mutation, ran `SkaffoldProdProfilesShouldHoldOnlyTheKustomizeSwapPatches` | fix: SyncScheduleTests.cs:139-141 | caught: failed 1 (ops and paths lists differ); restored: passes |
| E30 | `skaffold diagnose -p prod` and `-p prod,prod-local` grep defaultNamespace; no profile (local) | bug class: default namespace | caught: absent in prod and prod-local, local still `defaultNamespace: autonomics` |
| E31 | `skaffold render -p prod,prod-local --offline=true --digest-source=none` (site.local.env copied in, then removed), namespaces read; `kubectl --context rancher-desktop apply --dry-run=client` | bug class: object without namespace | caught: every object but Namespace names autonomics, the Grafana ConfigMap names observability; dry run applies all 9 objects, no namespace mismatch |
### Findings
none
### Outside the change
none
### Done-when
- Query checker `bad: 0` (Database panels the allowed exception) — met: round 5 E25 (JSON unchanged since).
- Draft posted, screenshotted at 1920 and 1280 — met: round 5 E26; deletion deferred as round 2 records.
- kustomize prints the ConfigMap, key byte-equal — met: E31 renders it in observability; round 1 E8.
- Tests in `test_manifests.py` — met: E28, round 6 E27.
- C# test red at Base proves the Npgsql meter — met: round 1 E1.
- Falsifier experiment, named test red — met: E28, E29.
- `make visual` none, `make check`, `make check-task` — pending: check-task.
### Observations
none
### Not reviewed
- The real prod `kubectl apply` (never run by the falsifier); only the local dry run.

## Round 8 — 78958257 (re-check of round 7)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I reverted the dashboard title to "Autonomics" in the scratch worktree at 78958257; I expected
`test_dashboard_has_its_uid_and_only_the_known_datasources` to go red; it failed (`'autonomics' == 'autonomics'`), and
with the file restored all 8 GrafanaDashboardTests pass.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E32 | Title back to "Autonomics" in deploy/grafana/autonomics.json | fix: test_manifests.py:1279-1281 | caught: FAIL (8 run, 1 failure); restored: 8 OK |
| E33 | JSON parse; grep for the old title in deploy, docs, tests; read the LetUsCook provider | bug class: title equals folder | caught: JSON parses; no other reference to the old title; provider folder is `Autonomics` (line 45), uid links unaffected |
### Findings
none
### Outside the change
none
### Done-when
- Query checker `bad: 0` — met: round 5 E25 (queries unchanged).
- Draft posted and screenshotted — met: round 5 E26; the title change is cosmetic.
- kustomize ConfigMap — met: round 7 E31; only a JSON value changed.
- Tests in `test_manifests.py` — met: E32, round 7 E28.
- C# test red at Base — met: round 1 E1.
- Falsifier experiment, named test red — met: E32.
- `make check` / `make check-task` — pending: check-task.
### Observations
none
### Not reviewed
- Grafana 10.2 itself loading the renamed dashboard (prod only; never touched).
