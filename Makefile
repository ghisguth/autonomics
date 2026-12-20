# Development tasks. Run `make` for the list. Make targets are unprefixed; see AGENTS.md for the workflow.
SHELL  := /bin/bash -o pipefail
VENV   := .venv
PYTHON ?= $(shell if [ -x $(VENV)/bin/python ]; then echo $(VENV)/bin/python; else echo python3; fi)
CLIENT := src/Autonomics/ClientApp
SLN    := Autonomics.slnx

LOCK      := bash tools/resource-lock.sh
# The registry, the production hosts and both kube contexts are this site's settings (docs/infra/DEPLOY.md).
include deploy/site.env
# This deployment's real values override the neutral defaults above when the gitignored file exists.
-include deploy/site.local.env
CTX_LOCAL := $(AUTONOMICS_LOCAL_CONTEXT)
CTX_PROD  := $(AUTONOMICS_PROD_CONTEXT)
$(if $(CTX_LOCAL),,$(error AUTONOMICS_LOCAL_CONTEXT is empty or missing in deploy/site.env))
$(if $(CTX_PROD),,$(error AUTONOMICS_PROD_CONTEXT is empty or missing in deploy/site.env))

# Fail closed (docs/infra/DEPLOY.md, "Site settings"): deploy/site.env holds neutral example values, so every target
# that reaches the production kube context refuses to run until the gitignored deploy/site.local.env exists.
PROD_LOCAL := $(wildcard deploy/site.local.env)
prod-guard  = $(if $(PROD_LOCAL),,$(error deploy/site.local.env is missing: production never runs with the example values of deploy/site.env. Run cp deploy/site.env deploy/site.local.env and set the six values (docs/infra/DEPLOY.md "Site settings") then run again))

# Data targets: TARGET=local (default, Rancher Desktop Postgres on localhost:5440) or TARGET=prod (through the
# port-forward on localhost:5441, see `make prod-pf-check`).
TARGET   ?= local
# The POC checkout (the Python proof of concept); no default. data-import and data-export derive from it.
POC_DIR  ?=
PG_PORT  := $(if $(filter prod,$(TARGET)),5441,5440)
PG_MAIN  ?= Host=localhost;Port=$(PG_PORT);Database=autonomics;Username=postgres
PG_BLOBS ?= Host=localhost;Port=$(PG_PORT);Database=autonomics-blobs;Username=postgres
# The connection strings carry no password: Npgsql reads PGPASSWORD. $(call pg_env,<context>) puts it in the recipe's
# shell, from an existing PGPASSWORD or else from the cluster Secret (docs/infra/SECRETS.md). It is captured first: an
# assignment prefix such as PGPASSWORD="$(cmd)" would go on when cmd fails.
PG_CTX    := $(if $(filter prod,$(TARGET)),$(CTX_PROD),$(CTX_LOCAL))
pg_env     = pw="$${PGPASSWORD:-}"; [ -n "$$pw" ] || pw=$$(bash deploy/scripts/db-secret.sh password $(1)) || exit 1; export PGPASSWORD="$$pw";
DATA_LOCK = $(LOCK) $(if $(filter prod,$(TARGET)),prod,local-cluster) run $@
SEEDER    = dotnet run --project tools/Autonomics.Seeder --
COMPOSE   = docker compose$(if $(MOCK), -f docker-compose.yml -f docker-compose.mock.yml)
PF_CMD    = kubectl --context=$(CTX_PROD) -n autonomics-storage port-forward svc/postgres 5441:5432
PF_CHECK  = { nc -z localhost 5441 2>/dev/null || { echo "❌ No port-forward to production Postgres on localhost:5441. In another terminal:"; echo "   $(PF_CMD)"; exit 1; }; }

.DEFAULT_GOAL := help
.PHONY: help bootstrap clean build test test-py test-client format dev-server mock-garmin locks
.PHONY: visual visual-accept visual-report
.PHONY: check check-task check-batch next status status-short order show start-task end-task start-batch end-batch batch-add
.PHONY: land set-cap batch-move scratch save-review
.PHONY: data-import data-export samples db-seed blob-seed db-sync blob-sync mock-clean prod-pf-check
.PHONY: infra-check infra-check-prod deploy-dev-cert prod-tls-copy initialize-storage initialize-storage-prod
.PHONY: initialize-rancher initialize-prod skaffold-config-prod migrate migrate-prod deploy deploy-prod e2e e2e-prod sync-run sync-run-prod
.PHONY: postgres-secret-upload postgres-secret-upload-prod postgres-secret-update postgres-secret-update-prod
.PHONY: compose-up compose-down compose-seed compose-proof compose-backup compose-restore
.PHONY: db-backup db-restore backup-pull api-token-secret-upload api-token-secret-upload-prod api-token-secret-update
.PHONY: api-token-secret-update-prod garmin-secret-upload garmin-secret-upload-prod garmin-secret-update
.PHONY: garmin-secret-update-prod garmin-probe garmin-backfill public-export-plan public-export

help: ## Show this help
	@awk '\
	/^##@/ { \
		n++; type[n] = "group"; sub(/^##@[ ]*/, ""); text[n] = $$0; next \
	} \
	/^##  / { \
		n++; type[n] = "var"; sub(/^##  /, ""); text[n] = $$0; next \
	} \
	/^[a-zA-Z0-9_-]+:.*##/ { \
		n++; type[n] = "target"; \
		target = substr($$0, 1, index($$0, ":") - 1); \
		name[n] = target; \
		tlen = length(target); \
		if (tlen > max_len) max_len = tlen; \
		desc = $$0; \
		sub(/^.*##[ ]*/, "", desc); \
		text[n] = desc; \
		next \
	} \
	END { \
		width = max_len + 2; \
		if (width < 20) width = 20; \
		indent = "   "; \
		desc_col = 3 + width + 1; \
		var_indent = sprintf("%*s", desc_col, ""); \
		print "🎯 Autonomics: make targets\n"; \
		for (i = 1; i <= n; i++) { \
			if (type[i] == "group") { \
				print "\n" text[i] \
			} else if (type[i] == "target") { \
				printf "%s%-*s %s\n", indent, width, name[i], text[i] \
			} else if (type[i] == "var") { \
				printf "%s%s\n", var_indent, text[i] \
			} \
		} \
		print "\nUsage: make <target> [VAR=value ...]" \
	}' $(MAKEFILE_LIST)

##@ 🛠️ Setup
bootstrap: ## Create .venv (ruff, PyYAML), install SPA packages, restore .NET packages (needs network)
	@[ -d $(VENV) ] || python3 -m venv $(VENV)
	$(VENV)/bin/python -m pip install --quiet --upgrade pip
	$(VENV)/bin/python -m pip install --quiet -r requirements-dev.txt
	@if [ -f $(CLIENT)/package-lock.json ]; then cd $(CLIENT) && npm ci --no-audit --no-fund; fi
	@if [ -f $(SLN) ]; then dotnet restore $(SLN); fi

clean: ## Remove bin/obj, __pycache__ and SPA build output
	find . -name __pycache__ -type d -not -path './$(VENV)/*' -prune -exec rm -rf {} +
	find src tools -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} + 2>/dev/null || true
	rm -rf $(CLIENT)/dist src/Autonomics/wwwroot

##@ 🧪 Build and test
build: ## dotnet build of the whole solution (warnings are errors)
	dotnet build $(SLN)

test: ## C# unit and component tests (end-to-end tests opt out; see make e2e)
	dotnet test $(SLN)

test-py: ## Python tool tests (tools/tests, unittest)
	$(PYTHON) -m unittest discover -s tools/tests

test-client: ## SPA tests (vitest)
	cd $(CLIENT) && npm test

visual: ## Visual regression: render the SPA in the pinned Playwright container against fixtures and compare with the baselines
##  ONLY=<grep>  runs only the matching shots   (docs/features/visual-testing.md)
	@ONLY='$(ONLY)' $(LOCK) visual run $@ bash $(CLIENT)/visual/run.sh compare

visual-accept: ## Take the new screenshots as the baselines, delete orphans (not with ONLY) and list every change
##  ONLY=<grep>  updates only the matching shots and never prunes
	@ONLY='$(ONLY)' $(LOCK) visual run $@ bash $(CLIENT)/visual/run.sh accept

visual-report: ## Open the HTML report of the last make visual run
	@bash $(CLIENT)/visual/run.sh report

format: ## Format C# (dotnet format) and the SPA (prettier, eslint --fix)
	dotnet format $(SLN)
	cd $(CLIENT) && npm run prettify && npm run lint:fix

dev-server: ## Run the API on https://localhost:5201 with the Vite dev server and MockGarmin on :5299 (holds the dev-server lock)
	@$(call pg_env,$(CTX_LOCAL)) $(LOCK) dev-server run $@ bash -c '\
		if ! nc -z localhost 5299 2>/dev/null; then \
			dotnet build tools/Autonomics.MockGarmin/Autonomics.MockGarmin.csproj --nologo -v q || exit 1; \
			dotnet tools/Autonomics.MockGarmin/bin/Debug/net11.0/Autonomics.MockGarmin.dll --urls http://localhost:5299 & \
			mock=$$!; \
			trap "kill $$mock 2>/dev/null" EXIT; \
			for _ in $$(seq 1 30); do curl -fsS http://localhost:5299/health >/dev/null 2>&1 && break; sleep 0.5; done; \
			curl -fsS http://localhost:5299/health >/dev/null || { echo "MockGarmin did not answer on http://localhost:5299 within 15 s" >&2; exit 1; }; \
		fi; \
		dotnet run --project src/Autonomics/Autonomics.csproj'

mock-garmin: ## Run MockGarmin, the local Garmin stand-in, on http://localhost:5299 (log in as dev@example.com / mock-password)
	dotnet run --project tools/Autonomics.MockGarmin/Autonomics.MockGarmin.csproj --urls http://localhost:5299

locks: ## Show the resource-lock holders, ages and queues
	@$(LOCK) status

##@ ✅ Checks (changes are judged on the lines added since BASE; old code is grandfathered)
check: ## Quick checks (about a minute): Python, Markdown, history, personal data, registry, C# build, SPA lint
##  BASE=sha  (default: the one make start-task recorded, else the root commit)   V=1  every finding
	$(PYTHON) tools/check.py quick $(if $(BASE),--base $(BASE)) $(if $(V),-v)

check-task: ## Everything a task needs (minutes): check, dotnet format, C#/Python/vitest suites, clean tree; writes the marker (queued on the tests lock)
##  BASE=sha  V=1
	@$(LOCK) tests run $@ $(PYTHON) tools/check.py task $(if $(BASE),--base $(BASE)) $(if $(V),-v)

check-batch: ## Before a production deploy (about 10 minutes): check-task from the batch base, make deploy, smoke via Traefik
##  BASE=sha  (default: the batch base make start-batch recorded)   V=1
	@$(LOCK) local-cluster run $@ $(PYTHON) tools/check.py batch $(if $(BASE),--base $(BASE)) $(if $(V),-v)

##@ 🗂️ Workflow (docs/features/README.md; the registry decides what runs)
next: ## The next step, with the exact command and <- YOU ARE HERE
##  ARGS=--color  (every read target takes ARGS: --color[=always|never|auto], --no-color)
	@$(PYTHON) tools/arg.py next $(ARGS)

status: ## Milestones, the open batch and every task
##  OPEN=1  (status and status-short: leave out done and cancelled rows)
	@$(PYTHON) tools/arg.py status $(if $(OPEN),--open) $(ARGS)

status-short: ## Milestones, the open batch and the open milestone's tasks
	@$(PYTHON) tools/arg.py status-short $(if $(OPEN),--open) $(ARGS)

todo: ## The orchestrator's TODO panel from the open batch: one OMP todo init call (ARGS=--plain: Claude Code lines)
	@$(PYTHON) tools/arg.py todo $(ARGS)

order: ## Open tasks in dependency order, in steps; TASKS=<ids>: the lane forecast of a proposed set
##  [TASKS=M1.1,M1.2]
	@$(PYTHON) tools/arg.py order $(if $(TASKS),--tasks '$(TASKS)') $(ARGS)

show: ## One task row, and whether its brief and report exist
##  ID=M1.4
	@$(PYTHON) tools/arg.py show '$(ID)' $(ARGS)

brief: ## A task's brief through mdcat (a task id or a file)
##  ID=M1.4  ARGS=--cat  (plain text)
	@$(PYTHON) tools/arg.py brief '$(ID)' $(ARGS)

report: ## A task's report through mdcat (a task id or a file)
##  ID=M1.4  ARGS=--cat  (plain text)
	@$(PYTHON) tools/arg.py report '$(ID)' $(ARGS)

start-task: ## Start a task or fix group: checks (brief committed), in-progress, commit registry, record BASE, print R=
##  ID=M1.4  (a fix group: ID=M1.7,M1.8)
	@$(PYTHON) tools/arg.py start '$(ID)'

land: ## Land a lane (caps.lanes > 1): rebase lane/<ID> onto main, re-stamp or exit 3 NEW ROUND, fast-forward main
##  ID=M1.4
	@$(PYTHON) tools/arg.py land '$(ID)'

scratch: ## The falsifier's worktree falsify-<ID> at a commit, with main's .venv and node_modules linked
##  ID=M1.4 [AT=<sha>]
	@$(PYTHON) tools/arg.py scratch '$(ID)' $(if $(AT),--at '$(AT)')

end-task: ## Finish a task or fix group: markers, stamp, report, lint the workflow files, done, commit
##  ID=M1.4
	@$(PYTHON) tools/arg.py end '$(ID)'

set-cap: ## Change a registry cap and commit it (workflow: caps.<name> <old> -> <new>)
##  LANES=1|2|3  or  CAP=batchTasks VALUE=6
	@$(PYTHON) tools/arg.py cap $(if $(LANES),lanes '$(LANES)','$(CAP)' '$(VALUE)')

start-batch: ## Open a batch from the last review's proposal, or from IDS
##  IDS=M1.1,M1.2
	@$(PYTHON) tools/arg.py batch-start $(if $(IDS),--ids '$(IDS)')

batch-add: ## Move existing tasks (any milestone) into the open batch, in dependency order
##  IDS=M1.2,M1.3  NEXT=1  (run them before the tasks not yet started)
	@$(PYTHON) tools/arg.py batch-add '$(IDS)' $(if $(NEXT),--next)

batch-move: ## Change the run order of not-started tasks already in the open batch (one commit)
##  IDS=M1.3  NEXT=1  (run them before the tasks not yet started)  or  BEFORE=M1.2
	@$(PYTHON) tools/arg.py batch-move '$(IDS)' $(if $(BEFORE),--before '$(BEFORE)',--next)

save-review: ## Check a batch review as end-batch will, then commit only that file (again after a rejection)
##  B=B001 REVIEW=docs/features/batches/B001.review.md
	@$(PYTHON) tools/arg.py save-review '$(B)' '$(REVIEW)'

end-batch: ## Close the open batch with the review's verdict (MILESTONE-DONE closes the milestone)
##  REVIEW=docs/features/batches/B001.review.md
	@$(PYTHON) tools/arg.py batch-end --review '$(REVIEW)'

##@ 💾 Data (docs/infra/DATA.md)
data-import: ## Copy the POC archive's source files into data/, printing counts per kind
##  FROM=<archive dir> or POC_DIR=<POC checkout>  FORCE=1 (overlay a non-empty data/, deletes nothing)  DRY_RUN=1
	@$(PYTHON) tools/data_archive.py import $(if $(FROM),--from '$(FROM)',$(if $(POC_DIR),--from '$(POC_DIR)/data')) $(if $(FORCE),--force) $(if $(DRY_RUN),--dry-run)

data-export: ## Copy data/ back into the POC folder (refuses changed files and a dirty git tree there)
##  TO=<archive dir> or POC_DIR=<POC checkout>  FORCE=1 (overwrite files changed there since import)  DRY_RUN=1
	@$(PYTHON) tools/data_archive.py export $(if $(TO),--to '$(TO)',$(if $(POC_DIR),--to '$(POC_DIR)/data')) $(if $(FORCE),--force) $(if $(DRY_RUN),--dry-run)

samples: ## Scrub one day of the archive into resources/samples/ (names, GPS, ids replaced; the check refuses the rest)
##  FROM=data (default)  DATE=newest complete day; the committed day: FROM=<POC checkout>/data DATE=2026-12-06
	@$(PYTHON) tools/samples.py $(if $(FROM),--from '$(FROM)') $(if $(DATE),--date '$(DATE)')

db-seed: ## Load data/ into the main database (raw tables, settings, HR zone profiles, workout-type overrides and day tags, idempotent, before/after table)
##  TARGET=local|prod  DRY_RUN=1  ARGS='extra seeder flags'
	@$(call pg_env,$(PG_CTX)) $(if $(filter prod,$(TARGET)),$(PF_CHECK) &&) $(DATA_LOCK) $(SEEDER) seed --connection '$(PG_MAIN)' $(if $(DRY_RUN),--dry-run) $(ARGS)

blob-seed: ## Load the FIT zips in data/ into the blob database (zip bytes verbatim with their sha256; DRY_RUN=1 writes nothing)
##  TARGET=local|prod  DRY_RUN=1  ARGS='extra seeder flags'
	@$(call pg_env,$(PG_CTX)) $(if $(filter prod,$(TARGET)),$(PF_CHECK) &&) $(DATA_LOCK) $(SEEDER) blobs-seed --connection '$(PG_BLOBS)' $(if $(DRY_RUN),--dry-run) $(ARGS)

db-sync: ## Write the raw tables, settings, HR zone profiles, workout-type overrides and day tags back into data/ as canonical files (fixed point; removes stale HR zone profile, override and day-tag files; refuses an empty-table removal without ARGS='--force-empty-removal')
##  TARGET=local|prod  DRY_RUN=1  ARGS='--force-empty-removal' overrides the empty-table refusal
	@$(call pg_env,$(PG_CTX)) $(if $(filter prod,$(TARGET)),$(PF_CHECK) &&) $(DATA_LOCK) $(SEEDER) sync --connection '$(PG_MAIN)' $(if $(DRY_RUN),--dry-run) $(ARGS)

blob-sync: ## Write the FIT zips back into data/ verbatim (never deletes)
##  TARGET=local|prod  DRY_RUN=1
	@$(call pg_env,$(PG_CTX)) $(if $(filter prod,$(TARGET)),$(PF_CHECK) &&) $(DATA_LOCK) $(SEEDER) blobs-sync --connection '$(PG_BLOBS)' $(if $(DRY_RUN),--dry-run) $(ARGS)

mock-clean: ## Local only: delete the rows the local mock sync wrote (source 'mock' in the raw tables, sync_runs and FIT blobs), then reprocess
##  DRY_RUN=1 counts without deleting and skips the reprocess; BASE_URL=https://localhost:5201/autonomics targets make dev-server; no TARGET=prod form
	@$(if $(filter prod,$(TARGET)),$(error mock-clean is local only: production never holds mock rows))$(call pg_env,$(CTX_LOCAL)) $(LOCK) local-cluster run $@ $(SEEDER) mock-clean --connection '$(PG_MAIN)' --blobs-connection '$(PG_BLOBS)' $(if $(DRY_RUN),--dry-run) $(ARGS)
	@$(if $(DRY_RUN),:,curl -sfk -X POST $(or $(BASE_URL),https://localhost/autonomics)/api/reprocess -H 'Content-Type: application/json' -d '{}' >/dev/null && echo "Reprocessed the projections.")

prod-pf-check: ## Check that the production Postgres port-forward is open on localhost:5441
	@$(prod-guard)
	@$(PF_CHECK)

##@ 🐳 Docker compose (docs/infra/DOCKER.md; an alternative to k3s, production stays k3s)
compose-up: ## Start Autonomics on plain docker at http://localhost:8080/autonomics/ (needs .env; MOCK=1 runs it against MockGarmin)
	@test -f .env || { echo "❌ No .env: run cp .env.example .env and fill in the empty values."; exit 1; }
	$(COMPOSE) up -d --build --wait
	@echo "✅ http://localhost:$$(sed -n 's/^AUTONOMICS_HTTP_PORT=//p' .env | grep . || echo 8080)/autonomics/$(if $(MOCK), (MockGarmin: log in with the password mock-password))"

compose-down: ## Stop the compose stack and keep its volume (the explicit wipe is in DOCKER.md; MOCK=1 stops the mock stack)
	$(COMPOSE) down --remove-orphans

compose-seed: ## Load data/ into the compose Postgres (db-seed, blob-seed, then reprocess; DRY_RUN=1 writes nothing; never MOCK=1)
	@$(if $(MOCK),$(error compose-seed loads real data: the mock stack never holds it))test -f .env || { echo "❌ No .env: run cp .env.example .env first."; exit 1; }
	@bash -c 'set -euo pipefail; set -a; . ./.env; set +a; \
		main="Host=localhost;Port=$${POSTGRES_HOST_PORT:-5442};Database=autonomics;Username=postgres;Password=$$POSTGRES_PASSWORD"; \
		blobs="Host=localhost;Port=$${POSTGRES_HOST_PORT:-5442};Database=autonomics-blobs;Username=postgres;Password=$$POSTGRES_PASSWORD"; \
		$(SEEDER) seed --connection "$$main" $(if $(DRY_RUN),--dry-run) $(ARGS); \
		$(SEEDER) blobs-seed --connection "$$blobs" $(if $(DRY_RUN),--dry-run) $(ARGS); \
		$(if $(DRY_RUN),:,curl -sf -X POST "http://localhost:$${AUTONOMICS_HTTP_PORT:-8080}/autonomics/api/reprocess" -H "Content-Type: application/json" -d "{}" >/dev/null && echo "Reprocessed the projections.")'

compose-proof: ## Prove the compose stack end to end in its own project (autonomics-proof): mock sync, TZ, schedule (minutes; docker, jq, curl)
	@bash tools/compose-proof.sh

compose-backup: ## Dump both compose databases into a new verified folder (COMPOSE_BACKUP_DIR; MOCK=1 the mock stack)
	@test -f .env || { echo "❌ No .env: run cp .env.example .env first."; exit 1; }
	@MOCK='$(MOCK)' COMPOSE_BACKUP_DIR='$(COMPOSE_BACKUP_DIR)' bash tools/compose-backup.sh backup

compose-restore: ## Replace both compose databases from DIR (stops app and scheduler, migrates, starts them again)
##  DIR=<folder with SHA256SUMS>  CONFIRM=<compose project name, e.g. autonomics>  MOCK=1 (the mock stack)
	@test -f .env || { echo "❌ No .env: run cp .env.example .env first."; exit 1; }
	@MOCK='$(MOCK)' DIR='$(DIR)' CONFIRM='$(CONFIRM)' bash tools/compose-backup.sh restore

##@ ☸️ Cluster (docs/infra/DEPLOY.md; production needs the user's go-ahead)
infra-check: ## Check the local cluster prerequisites: Traefik with its CRDs, observability (docs/infra/LOCAL-DEV.md)
	@kubectl --context=$(CTX_LOCAL) get --raw /readyz >/dev/null 2>&1 || { echo "❌ $(CTX_LOCAL) is not reachable: start Rancher Desktop."; exit 1; }
	@kubectl --context=$(CTX_LOCAL) -n kube-system get deploy traefik >/dev/null 2>&1 || { echo "❌ Traefik missing in kube-system: enable it in Rancher Desktop (Preferences, Kubernetes, Enable Traefik), which installs it with its CRDs."; exit 1; }
	@kubectl --context=$(CTX_LOCAL) get crd ingressroutes.traefik.io >/dev/null 2>&1 || { echo "❌ Traefik CRDs missing (ingressroutes.traefik.io): install Traefik with its CRDs, as Rancher Desktop ships it."; exit 1; }
	@kubectl --context=$(CTX_LOCAL) get namespace observability >/dev/null 2>&1 || { echo "⚠️  observability namespace missing (telemetry export will fail quietly): the app sends OTLP to aspire-dashboard.observability:18889 (docs/infra/LOCAL-DEV.md)."; }
	@echo "✅ $(CTX_LOCAL) shared infrastructure present."

infra-check-prod: ## Check the production prerequisites (Traefik CRDs, registry, observability)
	@$(prod-guard)
	@kubectl --context=$(CTX_PROD) get --raw /readyz >/dev/null 2>&1 || { echo "❌ $(CTX_PROD) is not reachable."; exit 1; }
	@kubectl --context=$(CTX_PROD) get crd ingressroutes.traefik.io >/dev/null 2>&1 || { echo "❌ Traefik CRDs missing on $(CTX_PROD) (ingressroutes.traefik.io): production needs Traefik with its CRDs and a websecure entry point."; exit 1; }
	@kubectl --context=$(CTX_PROD) get namespace registry >/dev/null 2>&1 || { echo "❌ registry namespace missing on $(CTX_PROD): this check expects the in-cluster image registry $(AUTONOMICS_REGISTRY) in namespace registry (docs/infra/DEPLOY.md)."; exit 1; }
	@kubectl --context=$(CTX_PROD) get namespace observability >/dev/null 2>&1 || { echo "⚠️  observability namespace missing (telemetry export will fail quietly): the app sends OTLP to otel-collector.observability:4317."; }
	@echo "✅ $(CTX_PROD) shared infrastructure present."

deploy-dev-cert: ## Export the .NET dev certificate into the local autonomics namespace as the TLS secret
	@kubectl --context=$(CTX_LOCAL) create namespace autonomics --dry-run=client -o yaml | kubectl --context=$(CTX_LOCAL) apply -f - >/dev/null
	@_TMP=$$(mktemp -d); trap 'rm -rf "$$_TMP"' EXIT; \
	dotnet dev-certs https --export-path="$$_TMP/tls.crt" --format=pem --no-password >/dev/null || { echo "❌ dotnet dev-certs export failed."; exit 1; }; \
	kubectl --context=$(CTX_LOCAL) -n autonomics create secret tls tls --cert="$$_TMP/tls.crt" --key="$$_TMP/tls.key" --dry-run=client -o yaml | kubectl --context=$(CTX_LOCAL) apply -f - >/dev/null; \
	echo "✅ TLS secret 'tls' deployed to autonomics on $(CTX_LOCAL)."

prod-tls-copy: ## Copy the production TLS secret named in deploy/site.env into autonomics as tls
	@$(prod-guard)
	$(if $(AUTONOMICS_PROD_TLS_NAMESPACE),,$(error AUTONOMICS_PROD_TLS_NAMESPACE is empty or missing in deploy/site.env))
	$(if $(AUTONOMICS_PROD_TLS_SECRET),,$(error AUTONOMICS_PROD_TLS_SECRET is empty or missing in deploy/site.env))
	@kubectl --context=$(CTX_PROD) create namespace autonomics --dry-run=client -o yaml | kubectl --context=$(CTX_PROD) apply -f - >/dev/null
	@kubectl --context=$(CTX_PROD) -n $(AUTONOMICS_PROD_TLS_NAMESPACE) get secret $(AUTONOMICS_PROD_TLS_SECRET) -o json \
		| jq 'del(.metadata.namespace, .metadata.uid, .metadata.resourceVersion, .metadata.creationTimestamp, .metadata.ownerReferences, .metadata.managedFields, .metadata.annotations) | .metadata.name = "tls"' \
		| kubectl --context=$(CTX_PROD) -n autonomics apply -f - >/dev/null
	@echo "✅ TLS secret $(AUTONOMICS_PROD_TLS_NAMESPACE)/$(AUTONOMICS_PROD_TLS_SECRET) copied into autonomics as tls on $(CTX_PROD)."

initialize-storage: ## Deploy the local Postgres (namespace autonomics-storage; on the host at localhost:5440)
	@bash deploy/scripts/db-secret.sh check $(CTX_LOCAL) --no-server
	@$(LOCK) local-cluster run $@ skaffold run --profile storage --kube-context=$(CTX_LOCAL)

initialize-storage-prod: ## Deploy the production volume, Postgres and the nightly backup CronJob
	@$(prod-guard)
	@bash deploy/scripts/db-secret.sh check $(CTX_PROD)
	@$(LOCK) prod run $@ bash -c 'skaffold run --profile prod,storage-volume --kube-context=$(CTX_PROD) && skaffold run --profile prod,storage --kube-context=$(CTX_PROD)'

skaffold-config-prod: ## Save the production registry as skaffold's default-repo for $(CTX_PROD) (writes ~/.skaffold/config)
	@$(prod-guard)
	@repo="$$(bash -c '. deploy/scripts/site.sh && site_value AUTONOMICS_REGISTRY')" || exit $$?; \
	skaffold config set --kube-context=$(CTX_PROD) default-repo "$$repo"

initialize-rancher: infra-check deploy-dev-cert postgres-secret-upload initialize-storage api-token-secret-upload migrate deploy ## First local deploy: infra check, cert, storage, token, migrations, app
	@echo "✅ Autonomics is up: https://localhost/autonomics/"

initialize-prod: infra-check-prod skaffold-config-prod postgres-secret-upload-prod initialize-storage-prod prod-tls-copy api-token-secret-upload-prod migrate-prod ## First production setup (then make deploy-prod)
	@echo "✅ Production prepared. Next: make garmin-secret-upload-prod (if not done) and make deploy-prod."

migrate: ## Run the dbmate migration Jobs on Rancher Desktop
	@bash deploy/scripts/migrate.sh $(CTX_LOCAL)

migrate-prod: ## Run the dbmate migration Jobs in production
	@$(prod-guard)
	@bash deploy/scripts/migrate.sh $(CTX_PROD)

deploy: ## Build, test, migrate, deploy and verify (e2e) on Rancher Desktop
	@bash deploy/scripts/deploy.sh $(CTX_LOCAL)

deploy-prod: ## The same pipeline in production; refuses unless make check-batch passed at HEAD
##  WHY='reason'  (deploy without the marker; the reason is printed)
	@$(prod-guard)
	@$(PYTHON) tools/check.py deploy-gate $(if $(WHY),--why '$(WHY)')
	@bash deploy/scripts/deploy.sh $(CTX_PROD) prod

e2e: ## Run the in-cluster end-to-end tests against the local deployment
	@bash deploy/scripts/e2e.sh $(CTX_LOCAL)

e2e-prod: ## Run the in-cluster end-to-end tests against production
	@$(prod-guard)
	@bash deploy/scripts/e2e.sh $(CTX_PROD) prod

sync-run: ## Trigger the day sync CronJob once on Rancher Desktop and show its log
	@kubectl --context=$(CTX_LOCAL) -n autonomics delete job sync-run-manual --ignore-not-found >/dev/null
	@kubectl --context=$(CTX_LOCAL) -n autonomics create job sync-run-manual --from=cronjob/garmin-sync-day
	@kubectl --context=$(CTX_LOCAL) -n autonomics wait --for=condition=complete --timeout=120s job/sync-run-manual
	@kubectl --context=$(CTX_LOCAL) -n autonomics logs job/sync-run-manual

sync-run-prod: ## Trigger the day sync CronJob once in production and show its log
	@$(prod-guard)
	@kubectl --context=$(CTX_PROD) -n autonomics delete job sync-run-manual --ignore-not-found >/dev/null
	@kubectl --context=$(CTX_PROD) -n autonomics create job sync-run-manual --from=cronjob/garmin-sync-day
	@kubectl --context=$(CTX_PROD) -n autonomics wait --for=condition=complete --timeout=120s job/sync-run-manual
	@kubectl --context=$(CTX_PROD) -n autonomics logs job/sync-run-manual

garmin-backfill: ## Walk 30-day chunks of older Garmin history down to FROM: FROM=yyyy-MM-dd [BASE_URL=https://localhost/autonomics]
##  Default BASE_URL is the local deployment (MockGarmin). Against a real install it CONTACTS GARMIN: the user's to run, never an agent
	@test -n "$(FROM)" || { echo "❌ FROM=yyyy-MM-dd is required: the oldest day to fetch" >&2; exit 1; }
	@curl -sSk --fail-with-body --write-out '\n' -X POST "$(or $(BASE_URL),https://localhost/autonomics)/api/sync/garmin/backfill" -H 'Content-Type: application/json' -d '{"from":"$(FROM)"}'

db-backup: ## Run the production backup CronJob now and print its log
	@$(prod-guard)
	@$(LOCK) prod run $@ bash -c '\
		bash deploy/scripts/backup-guard.sh $(CTX_PROD) && \
		kubectl --context=$(CTX_PROD) -n autonomics-storage delete job postgres-backup-manual --ignore-not-found && \
		kubectl --context=$(CTX_PROD) -n autonomics-storage create job postgres-backup-manual --from=cronjob/postgres-backup && \
		kubectl --context=$(CTX_PROD) -n autonomics-storage wait --for=condition=complete --timeout=900s job/postgres-backup-manual && \
		kubectl --context=$(CTX_PROD) -n autonomics-storage logs "$$(kubectl --context=$(CTX_PROD) -n autonomics-storage get pods -l job-name=postgres-backup-manual --field-selector=status.phase=Succeeded -o name | tail -n 1)"'

RESTORE_OVERRIDES = {"spec":{"volumes":[{"name":"backups","hostPath":{"path":"/data/k3s-pv/autonomics-backups","type":"DirectoryOrCreate"}}],"containers":[{"name":"restore","image":"postgres:17","command":["sleep","1800"],"envFrom":[{"configMapRef":{"name":"postgres-backup-config"}}],"env":[{"name":"PGPASSWORD","valueFrom":{"secretKeyRef":{"name":"postgres-credentials","key":"password"}}}],"volumeMounts":[{"name":"backups","mountPath":"/backups"}],"resources":{"requests":{"cpu":"50m","memory":"128Mi"},"limits":{"memory":"1Gi"}}}]}}
TARGET_DB ?= autonomics-restore-check
db-restore: ## List production dumps, or restore DUMP (in production) or FROM (a local copy) into TARGET_DB (scratch by default)
##  DUMP=autonomics-20261209-030000.dump  or  FROM=<dir>/<STAMP>/<file>.dump (needs its SHA256SUMS)
##  TARGET_DB=autonomics-restore-check  ALLOW_LIVE_RESTORE=1 (live databases)
	@$(prod-guard)
	@DUMP='$(DUMP)' FROM='$(FROM)' TARGET_DB='$(TARGET_DB)' ALLOW_LIVE_RESTORE='$(or $(ALLOW_LIVE_RESTORE),0)' RESTORE_OVERRIDES='$(RESTORE_OVERRIDES)' bash deploy/scripts/db-restore.sh $(CTX_PROD)

backup-pull: ## Copy the newest production dump pair to this Mac, verified (manual only)
##  BACKUP_PULL_DIR=$HOME/Backups/autonomics  BACKUP_PULL_KEEP=7
	@$(prod-guard)
	@bash deploy/scripts/backup-pull.sh $(CTX_PROD)

##@ 🔐 Secrets (docs/infra/SECRETS.md; nothing secret or personal is ever committed)
postgres-secret-upload: ## Create the local postgres-credentials secret with a generated password (skips if it exists)
	@bash deploy/scripts/db-secret.sh upload generate $(CTX_LOCAL)

postgres-secret-upload-prod: ## Store the production Postgres password in postgres-credentials (prompts; the server must accept it; skips if it exists)
	@$(prod-guard)
	@bash deploy/scripts/db-secret.sh upload prompt $(CTX_PROD)

postgres-secret-update: ## Replace the local Postgres password in postgres-credentials (prompts; ALTER ROLE first, see SECRETS.md) and restart the app
	@bash deploy/scripts/db-secret.sh update $(CTX_LOCAL)

postgres-secret-update-prod: ## Replace the production Postgres password in postgres-credentials (prompts; ALTER ROLE first, see SECRETS.md) and restart the app
	@$(prod-guard)
	@bash deploy/scripts/db-secret.sh update $(CTX_PROD)

api-token-secret-upload: ## Create the local API token secret with a random value (skips if it exists)
	@$(call upload_token,$(CTX_LOCAL),skip)

api-token-secret-upload-prod: ## Create the production API token secret with a random value (skips if it exists)
	@$(prod-guard)
	@$(call upload_token,$(CTX_PROD),skip)

api-token-secret-update: ## Replace the local API token with a new random value
	@$(call upload_token,$(CTX_LOCAL),replace)

api-token-secret-update-prod: ## Replace the production API token with a new random value
	@$(prod-guard)
	@$(call upload_token,$(CTX_PROD),replace)

garmin-secret-upload: ## Store the Garmin account e-mail in the local garmin-identity secret (prompts; skips if it exists)
	@$(call upload_garmin,$(CTX_LOCAL),skip)

garmin-secret-upload-prod: ## Store the Garmin account e-mail in the production garmin-identity secret (prompts)
	@$(prod-guard)
	@$(call upload_garmin,$(CTX_PROD),skip)

garmin-secret-update: ## Replace the Garmin account e-mail locally (prompts)
	@$(call upload_garmin,$(CTX_LOCAL),replace)

garmin-secret-update-prod: ## Replace the Garmin account e-mail in production (prompts)
	@$(prod-guard)
	@$(call upload_garmin,$(CTX_PROD),replace)

# The Garmin login probe: a bind source must lie under $HOME on Rancher Desktop (a /tmp source mounts as an empty directory).
PROBE_OUT   = $(HOME)/.cache/autonomics/garmin-probe
PROBE_IMAGE = mcr.microsoft.com/dotnet/aspnet:11.0
PROBE_TOKENS = $(abspath $(TOKENS))

garmin-probe: ## CONTACTS REAL GARMIN, the user's to run (never an agent): the login probe, once, in the app's Linux image
##  MODE=login  or  MODE=refresh TOKENS=<garminconnect token JSON under your home directory>  (docs/architecture/GARMIN.md 1.1)
	$(if $(filter login refresh,$(MODE)),,$(error MODE=login or MODE=refresh is required))
	$(if $(filter refresh,$(MODE)),$(if $(TOKENS),,$(error MODE=refresh needs TOKENS=<token json>)))
	$(if $(and $(TOKENS),$(if $(filter $(HOME)/%,$(PROBE_TOKENS)),,x)),$(error TOKENS must lie under $(HOME) (Rancher Desktop mounts nothing else)))
	@mkdir -p "$(PROBE_OUT)"
	dotnet publish tools/Autonomics.GarminProbe/Autonomics.GarminProbe.csproj -c Release -o "$(PROBE_OUT)" /p:UseAppHost=false --nologo -v q
	docker run --rm -it -v "$(PROBE_OUT):/probe:ro" $(if $(filter refresh,$(MODE)),-v "$(PROBE_TOKENS):/tokens/tokens.json:ro") $(PROBE_IMAGE) dotnet /probe/Autonomics.GarminProbe.dll $(MODE) $(if $(filter refresh,$(MODE)),/tokens/tokens.json)

# $(call upload_token,<context>,skip|replace): a 32-byte random hex token in api-token-secret (key ApiToken__Token).
define upload_token
kubectl --context=$(1) create namespace autonomics --dry-run=client -o yaml | kubectl --context=$(1) apply -f - >/dev/null; \
if [ "$(2)" = skip ] && kubectl --context=$(1) -n autonomics get secret api-token-secret >/dev/null 2>&1; then \
	echo "✅ api-token-secret already exists on $(1); skipping (make api-token-secret-update$(if $(filter $(CTX_PROD),$(1)),-prod) replaces it)."; \
else \
	_TOKEN=$$(openssl rand -hex 32); \
	kubectl --context=$(1) -n autonomics create secret generic api-token-secret --from-literal=ApiToken__Token="$$_TOKEN" --dry-run=client -o yaml | kubectl --context=$(1) apply -f - >/dev/null; \
	echo "✅ api-token-secret written on $(1) (the value is never printed)."; \
fi
endef

# $(call upload_garmin,<context>,skip|replace): the account e-mail in garmin-identity (key Garmin__Email). The password
# is never stored: it is typed into the app's re-auth dialog when tokens expire.
define upload_garmin
kubectl --context=$(1) create namespace autonomics --dry-run=client -o yaml | kubectl --context=$(1) apply -f - >/dev/null; \
if [ "$(2)" = skip ] && kubectl --context=$(1) -n autonomics get secret garmin-identity >/dev/null 2>&1; then \
	echo "✅ garmin-identity already exists on $(1); skipping (make garmin-secret-update$(if $(filter $(CTX_PROD),$(1)),-prod) replaces it)."; \
else \
	read -r -p "Garmin account e-mail: " _EMAIL; \
	if [ -z "$$_EMAIL" ]; then echo "❌ No e-mail entered; aborting."; exit 1; fi; \
	kubectl --context=$(1) -n autonomics create secret generic garmin-identity --from-literal=Garmin__Email="$$_EMAIL" --dry-run=client -o yaml | kubectl --context=$(1) apply -f - >/dev/null; \
	echo "✅ garmin-identity written on $(1)."; \
fi
endef

##@ 🌐 Public export (docs/infra/PUBLIC-EXPORT.md; never runs git filter-repo in this checkout)
public-export-plan: ## Show the export's drop paths, stripped blobs, rule count, dropped-only commits and images to review
	@$(PYTHON) tools/public_export.py plan

public-export: ## Clone main into TO, rewrite history with git-filter-repo, remove origin and verify blob by blob against HEAD
##  TO=<empty or new directory outside this checkout>
	$(if $(TO),,$(error TO=<dir> is required))
	@$(PYTHON) tools/public_export.py export --to '$(TO)'
