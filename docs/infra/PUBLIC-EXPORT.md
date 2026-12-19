# Public export: release checklist

This repository stays private and is never rewritten. The public repository is a **filtered copy with history**: a
fresh clone of this one, rewritten once with `git filter-repo` so every commit keeps its date, author and message but
no commit carries an identifier of the owner or this site. The same filter, run again later on a fresh clone, gives
the same commit ids, so new work reaches the public repository as an ordinary fast-forward push.

The owner chose this over a one-commit export on 2026-12-15: the history is part of the project. The author name and
address on every commit stay as they are (the owner's choice).

On 2026-12-18 the owner refined the scope:
- no PII anywhere in history;
- keep the history of code commits;
- keep briefs, reports, run logs, batch reviews and the workflow itself, sanitized with replacements applied;
- keep the public tree at HEAD matching today's tree (only files already gone at HEAD are dropped);
- replace the production machine name with the code name `prodserver`.

## What the history holds today
A scan of every blob and every commit message (2026-12-15, 2,684 commits) found:
- **The owner's home path** in seven files, all under `docs/features/` (four briefs, three run logs of M2.19).
- **An elevation trace** of one real run in the first two revisions of
  `resources/samples/garmin/activities/90000000010.zip` (fixed at HEAD by M5.8, still in history).
- **This site's names** (registry, kube context, production hosts, the TLS source namespace) in about 50 files.
- Nothing else: no token or key, no GPS field, no Garmin profile id or name except the scrubbed samples, no personal
  data in any commit message.

## Inputs (`tools/public_export.yaml`)
`tools/public_export.yaml` holds only non-secret configuration:
- `drop_paths`: paths already gone at HEAD (`tools/poc_parity.py`, `tools/poc_parity.yaml`,
  `tools/tests/test_poc_parity.py`, `tools/tests/fixtures/poc-report.md`, `tools/tests/golden/poc-parity.txt`).
- `strip_blobs`: the three early revisions of the sample zips: blobs `4d5f72d5b0a82e3bf57824163350e033d979e272`,
  `5c8dc4cad59ccca4190b526352b25fada307c8be` and `07538088e9d426839d5bac509aa1639bf360acf6`.
- `allowed_email_domains`: `postgres.autonomics` and `host.docker.internal` (connection-URL hosts).
- `rename_words`: maps the production machine name to `prodserver` (whole-word rules for title, lower and upper
  spellings, applied after site-value literals so host rules replace first).

Replacements built at run time (never committed):
1. every `AUTONOMICS_*` value in `deploy/site.local.env` that differs from `deploy/site.env`, plus each host in
   `AUTONOMICS_PROD_HOST_RULE` mapped to the first tracked host (literal rules, longest first);
2. the owner's home directory mapped to `~` (literal rule);
3. every `[pattern, replacement]` rule in `resources/redact.json` (regex rules, in file order);
4. `rename_words` from `tools/public_export.yaml` (whole-word regex rules, in sorted key order).

Built container images, publish folders and release binaries are never exported: the Garmin FIT SDK licence forbids
redistribution, see [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md). Publish source only.

Gitignored files (`data/`, `.env`, `resources/redact.json`, `deploy/site.local.env`, build output) were never
committed and need nothing.

## Before the export (in this repository)
1. Close the open work (M2's live week and reprocess before publishing publicly), so the first public commit is a
   reviewed one.
2. Ensure `resources/redact.json` (gitignored) lists the owner's name, home path, production host names and any other
   identifier.
3. Ensure `deploy/site.local.env` (gitignored) holds this site's values while `deploy/site.env` keeps the neutral
   RFC 2606 defaults.
4. Run `make bootstrap` so `.venv/bin/git-filter-repo` is installed.
5. Run `make public-export-plan` to inspect the drop paths, stripped blob ids, replacement rule count, dropped-only
   commit count and the list of non-baseline PNG/JPEG blobs to review by eye.

## Export steps
1. Ensure `resources/redact.json` and `deploy/site.local.env` exist in this checkout.
2. Export into an empty or new directory outside this checkout:

   ```bash
   make public-export TO=/private/tmp/autonomics/public-export/rehearsal
   ```

   This clones `main` alone into `TO`, runs `git filter-repo` inside `TO` (never in this checkout), removes `origin`
   from `TO`, and runs `tools/public_export.py verify TO --source .` to check every blob, PNG text/eXIf chunk, commit
   message, history structure and HEAD parity against this repository's `main`.
3. Review the `verify` output (it masks any matched value and must exit 0 with 0 findings) and inspect every image
   listed by `make public-export-plan`.
4. Owner checks in the exported directory:
   - run `gitleaks detect --source <dir> --log-opts=--all` with gitleaks `8.30.1` (matching `GITLEAKS_VERSION` in
     `.github/workflows/ci.yml`; must report no finding);
   - run `make compose-up MOCK=1` in `<dir>` and confirm the app starts cleanly;
   - look through the README images and any non-baseline images listed by `make public-export-plan`.
5. **Private GitHub CI dry run** (before anything is public):
   - create a new **private** GitHub repository;
   - in the rehearsal directory (never this checkout), add that private repository as a remote and push `main` only;
   - watch `.github/workflows/ci.yml` run to completion; file a fix row for any red check.
6. Create the **public** GitHub repository and push `main` only from the verified export, with no tags from this
   repository, no image and no binary.

## Later releases
Run the same command on a fresh directory:

```bash
make public-export TO=<new export dir>
```

Because the inputs (drop paths, strip blobs, replacements) and rule ordering are deterministic, the rewritten commits
come out identical, so new commits push as a fast-forward. If a push is refused as non-fast-forward, an input changed:
find what changed before forcing anything.

## Known gaps
- The k3s route on the target cluster needs Traefik with its CRDs and the site settings in `deploy/site.env` (see
  DEPLOY.md, Prerequisites). The production TLS secret is never part of the export: `make prod-tls-copy` copies it at
  deploy time from the namespace and name in `deploy/site.env` into `autonomics` as `tls`.
- Commit messages name registry ids (`M4.2`, `B013`) and `DECISIONS.md` links some records; those records now stay in
  the public copy (sanitized with replacements applied).
