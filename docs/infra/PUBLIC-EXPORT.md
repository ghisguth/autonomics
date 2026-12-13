# Public export: release checklist

This repository stays private. A public release is a fresh-history export: the tree of one tag, unpacked into a new
repository with one first commit. This repository, its branches and its history are never pushed anywhere public.

## Why not this repository
- Every commit carries the owner's real name and personal mailbox as author and committer. An export of one tree has
  no history to leak.
- `deploy/site.env` is tracked on purpose (M5.4): it names this site's image registry, kube contexts and production
  hosts. The export ships the neutral values of `deploy/site.example.env` instead.
- `docs/features/` and the agent harness are dated records of the owner's cluster, data and workflow, written for the
  owner's setup.

## Leave out
- `docs/features/`, except `docs/features/visual-testing.md` (the visual test guide that the Makefile and
  `src/Autonomics/ClientApp/visual/run.sh` name): the registry, briefs, reports, falsifier runs and batch reviews.
- `.claude/`, `.agents/`, `.omp/` and `AGENTS.md`: the agent workflow.
- `docs/ideas/`: the owner's original blueprint, kept verbatim and never edited, so it still names the owner's machines.
- `docs/infra/PUBLIC-EXPORT.md`: this file, which is about this private repository.
- `deploy/site.env` with this site's values: the export gets a copy of `deploy/site.example.env` under that name,
  because the Makefile includes `deploy/site.env` and stops without it.
- Built container images, publish folders and release binaries, anywhere (a registry, Docker Hub, GitHub Releases):
  the Garmin FIT SDK licence forbids redistribution, see [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).
  Publish source only.

Gitignored files (`data/`, `.env`, `resources/redact.json`, build output) never reach the export: `git archive` reads
tracked files only.

## Steps
1. Tag the commit to publish on `main`, locally: `git tag -a v<version> -m 'Public release v<version>'`. The tag is
   never pushed from this repository.
2. From the repo root, export the tag without the left-out paths, add the visual test guide back and ship the neutral
   site file:

   ```bash
   TAG=v<version> EXPORT=../autonomics-public
   git archive --format=tar --output="$EXPORT.tar" "$TAG" -- . ':(exclude)docs/features' ':(exclude)docs/ideas' \
     ':(exclude).claude' ':(exclude).agents' ':(exclude).omp' ':(exclude)AGENTS.md' \
     ':(exclude)docs/infra/PUBLIC-EXPORT.md' ':(exclude)deploy/site.env'
   git archive --format=tar --output="$EXPORT-guide.tar" "$TAG" -- docs/features/visual-testing.md
   mkdir "$EXPORT" && tar -xf "$EXPORT.tar" -C "$EXPORT" && tar -xf "$EXPORT-guide.tar" -C "$EXPORT"
   cp "$EXPORT/deploy/site.example.env" "$EXPORT/deploy/site.env"
   rm -f "$EXPORT.tar" "$EXPORT-guide.tar"
   ```
3. In the export, list every link to a left-out file and rewrite or remove it (a hit on
   `docs/features/visual-testing.md` stays):

   ```bash
   grep -rn -E 'AGENTS\.md|docs/features/|ideas/blueprint|\.claude/|\.agents/|\.omp/|PUBLIC-EXPORT' .
   ```
   README's Development section and the blueprint link in `docs/PROJECT.md` are the ones a reader meets first.
4. In the export, search for this site's names and the owner's identifiers: the values of `AUTONOMICS_REGISTRY`,
   `AUTONOMICS_PROD_CONTEXT` and `AUTONOMICS_PROD_HOST_RULE` in this repository's `deploy/site.env`, the production
   machine's host name, and every pattern of `resources/redact.json`. Rewrite or remove each hit, code comments, test
   fixtures and golden files included.
5. Make the new repository under the publishing identity, never the personal mailbox; the whole tree is the first
   commit:

   ```bash
   cd "$EXPORT" && git init -b main
   git config user.name '<publishing name>' && git config user.email '<publishing address>'
   git add . && git commit -m 'chore: public release v<version>'
   git log --format='%an <%ae> %cn <%ce>' | sort -u
   ```
   The last command prints one line: the publishing identity.
6. In the export, `make bootstrap`, `make build`, `make test` and `make test-client` pass.
7. Push the new repository: source only, no image, publish folder or binary with it.

## Known gaps (decide at export time)
- The workflow tooling stays in the tree and reads left-out files: `tools/arg.py` and the Makefile's Workflow targets
  (`make status`, `make next`, `make start-task`) need `docs/features/registry.yaml`; `tools/check.py` (`make check`)
  lints the registry and reads briefs and reports. Either remove them with their tests (`tools/tests/test_arg.py`,
  `tools/tests/test_check.py`, their files under `tools/tests/golden/`) and Makefile targets, or ship an empty
  registry.
- `tools/poc_parity.py` and `tools/poc_parity.yaml` (and their tests and goldens): migration tools for the private
  proof of concept, to drop at export.
- The k3s route on the target cluster needs Traefik with its CRDs and the site settings in `deploy/site.env` (the
  export ships `site.example.env` under that name; see DEPLOY.md, Prerequisites). The production TLS secret is never
  part of the export: `make prod-tls-copy` copies it at deploy time from the namespace and name in `deploy/site.env`
  into `autonomics` as `tls`.
