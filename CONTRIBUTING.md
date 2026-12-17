# Contributing

Thanks for your interest! Autonomics is a single-user project maintained by one person, so read this first.

## Issues and pull requests

- **Issues are welcome**: bugs, documentation, ideas.
- **Pull requests by agreement first**: open an issue and agree on the change before writing code. Unplanned pull
  requests (new features, new scope) are likely to be declined, because the project's shape is deliberate, not
  because the work is unwelcome.

## Getting started

```bash
make bootstrap   # .venv (ruff, PyYAML), npm ci in the SPA, dotnet restore
make check       # the quick gate: lint, build, tests, docs
```

`make help` lists every target; `make test`, `make test-py` and `make test-client` run the three suites.

## How agents work on this repository

Most of the code was written by AI coding agents following the workflow in [AGENTS.md](AGENTS.md): one registry task
at a time, an architect's brief, an independent falsifier and the gates (`make check`, `make check-task`,
`make check-batch`). The workflow is in [AGENTS.md](AGENTS.md) and
[docs/features/README.md](docs/features/README.md).

## Never commit personal data

The rule from [AGENTS.md](AGENTS.md) is absolute: no e-mail addresses, tokens, passwords, home paths, real names or
GPS traces in code, tests, fixtures or logs. Health data and Garmin payloads live in the gitignored `data/` folder.
