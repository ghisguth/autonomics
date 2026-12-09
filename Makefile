# Development tasks. Run `make` for the list. Make targets are unprefixed; see AGENTS.md for the workflow.
SHELL  := /bin/bash -o pipefail
VENV   := .venv
PYTHON ?= $(shell if [ -x $(VENV)/bin/python ]; then echo $(VENV)/bin/python; else echo python3; fi)
CLIENT := src/Autonomics/ClientApp
SLN    := Autonomics.slnx

.DEFAULT_GOAL := help
.PHONY: help bootstrap clean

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
