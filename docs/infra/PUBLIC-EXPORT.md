# Public export: release checklist

This repository stays private and is never rewritten. The public repository is a **filtered copy with history**: a
fresh clone of this one, rewritten once with `git filter-repo` so every commit keeps its date, author and message but
no commit carries a record of the owner's data, cluster or workflow runs. The same filter, run again later on a fresh
clone, gives the same commit ids, so new work reaches the public repository as an ordinary fast-forward push.

The owner chose this over a one-commit export on 2026-12-15: the history is part of the project. The author name and
address on every commit stay as they are (the owner's choice).

## What the history holds today
A scan of every blob and every commit message (2026-12-15, 2,684 commits) found:
- **The owner's home path** in seven files, all under `docs/features/` (four briefs, three run logs of M2.19).
- **An elevation trace** of one real run in the first two revisions of
  `resources/samples/garmin/activities/90000000010.zip` (fixed at HEAD by M5.8, still in history).
- **This site's names** (registry, kube context, production hosts, the TLS source namespace) in about 50 files.
- **Real health metrics and production details** in the workflow records: briefs, reports, falsifier runs and batch
  reviews quote readings, sync runs and the production week.
- Nothing else: no token or key, no GPS field, no Garmin profile id or name except the scrubbed samples, no personal
  data in any commit message.

## Leave out of every commit
- `docs/features/briefs/`, `docs/features/reports/`, `docs/features/runs/`, `docs/features/batches/` and
  `docs/features/registry.yaml`: the dated records of the owner's data, cluster and runs. The workflow itself stays:
  the skills and agent definitions (`.claude/`, `.agents/`, `.omp/`), `AGENTS.md`, `tools/arg.py`, `tools/check.py`,
  `docs/features/README.md`, `DECISIONS.md`, `templates/` and `visual-testing.md`.
- `docs/ideas/`: the original blueprint, kept verbatim, names the owner's machines.
- `docs/infra/PUBLIC-EXPORT.md`: this file.
- `tools/poc_parity.py`, `tools/poc_parity.yaml`, `tools/tests/test_poc_parity.py`,
  `tools/tests/fixtures/poc-report.md` and `tools/tests/golden/poc-parity.txt`: migration tools for the private
  proof of concept.
- The three early revisions of the sample zips: blobs `4d5f72d5b0a82e3bf57824163350e033d979e272`,
  `5c8dc4cad59ccca4190b526352b25fada307c8be` and `07538088e9d426839d5bac509aa1639bf360acf6`.
- Built container images, publish folders and release binaries, anywhere: the Garmin FIT SDK licence forbids
  redistribution, see [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md). Publish source only.

Gitignored files (`data/`, `.env`, `resources/redact.json`, build output) were never committed and need nothing.

## Before the export (in this repository)
1. Close the open work: B013's fix rows, M2.11's live week and M2.32's reprocess, so the first public commit is a
   reviewed one.
2. Write `resources/redact.json` (gitignored): the owner's name, home path, the production host names and any other
   identifier. Today the file does not exist, so `make check` has no redaction rules at all.
3. Make the tree public-ready at HEAD, as normal tasks: `deploy/site.env` holds the neutral values of
   `deploy/site.example.env` (this site's values move to a gitignored override), the Makefile's workflow targets work
   with an empty `docs/features/registry.yaml`, the POC parity tools and their Makefile targets are gone, and README's
   Development section no longer links the left-out records.
4. Add what a public repository needs: `SECURITY.md` (LAN only, how to report a problem privately),
   `CONTRIBUTING.md` (a one-person project: issues welcome, pull requests by agreement) and a CI workflow that runs
   `make build`, `make test`, `make test-py` and `make test-client` and publishes nothing.

## Export steps
1. Install the tools: `brew install git-filter-repo gitleaks`.
2. Write the replacements file outside the repository (it names the owner's identifiers), for example
   `data/public-export/replacements.txt`, one rule per line:

   ```text
   literal:<home path>==>~
   literal:<production host>==>autonomics.example
   literal:<registry host>==>registry.example
   literal:<production kube context>==>production
   literal:<TLS source namespace>==>default
   ```
   Fill each value from `deploy/site.env` and `resources/redact.json`. Get the list right the first time: a rule
   added later changes old commits and forces a rewrite of the public repository.
3. Clone and filter, never in this checkout:

   ```bash
   EXPORT=../autonomics-public R=data/public-export
   git clone --no-local --single-branch --branch main . "$EXPORT" && cd "$EXPORT"
   git filter-repo --invert-paths \
     --path docs/features/briefs/ --path docs/features/reports/ --path docs/features/runs/ \
     --path docs/features/batches/ --path docs/features/registry.yaml --path docs/ideas/ \
     --path docs/infra/PUBLIC-EXPORT.md --path tools/poc_parity.py --path tools/poc_parity.yaml \
     --path tools/tests/test_poc_parity.py --path tools/tests/fixtures/poc-report.md \
     --path tools/tests/golden/poc-parity.txt \
     --strip-blobs-with-ids "../Autonomics/$R/strip-blobs.txt" \
     --replace-text "../Autonomics/$R/replacements.txt" --replace-message "../Autonomics/$R/replacements.txt"
   ```
   `strip-blobs.txt` lists the three blob ids above, one per line. Commits left empty (`task(…)` and `batch(…)`
   commits) are dropped; every other commit keeps its date, author and message.
4. Add the empty registry as the first new commit on top: `docs/features/registry.yaml` with no tasks and no batches.
5. Check the result:
   - every blob and message again for the home path, the host names, `@` addresses other than the author line, GPS
     fields and the redaction patterns (`git log -p --all | grep -E …`): no hit;
   - `gitleaks detect --source . --log-opts=--all`: no finding;
   - `git log --format='%an <%ae>' | sort -u` prints the one expected identity;
   - `make bootstrap`, `make build`, `make test`, `make test-py`, `make test-client` pass, and
     `make compose-up MOCK=1` starts the app from the clone.
6. Create the public repository and push `main` only, no tags from this repository, no image or binary.

## Later releases
Run the same steps on a fresh clone with the same three inputs (paths, blob list, replacements). The rewritten
commits come out identical, so the new ones push as a fast-forward. If a push is refused as non-fast-forward, an input
changed: find it before forcing anything.

## Known gaps
- The k3s route on the target cluster needs Traefik with its CRDs and the site settings in `deploy/site.env` (see
  DEPLOY.md, Prerequisites). The production TLS secret is never part of the export: `make prod-tls-copy` copies it at
  deploy time from the namespace and name in `deploy/site.env` into `autonomics` as `tls`.
- Commit messages name registry ids (`M4.2`, `B013`) whose briefs are not public, and `DECISIONS.md` links some
  reports. Both stay: they are history, and the links are dead only in the public copy.
