# Security

## Scope and design

Autonomics is a self-hosted, single-user dashboard for your own health data on a trusted network. There is **no
login** by design: anyone who can reach the app can read the data and trigger actions, syncs and reprocessing (only
the internal routes need a token). Run it on your LAN and never expose it to the internet. See "Scope and limits" in
[README.md](README.md).

## Reporting a vulnerability

Please do **not** open a public issue. Report privately through GitHub's private vulnerability reporting: the
repository's **Security** tab → "Report a vulnerability"
([how it works](https://docs.github.com/en/code-security/security-advisories/repository-security-policies/creating-a-private-vulnerability-report)).

## Supported versions

`main` only: the project has no releases or versioned branches, and fixes land on `main`.
