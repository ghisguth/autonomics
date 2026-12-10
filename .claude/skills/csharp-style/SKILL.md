---
name: csharp-style
description: Use when writing or editing any C# in this repo — src/, tools/, and test projects alike — covering naming conventions, analyzer (StyleCop/CA/IDE) errors, formatting rules, modern C# idioms, warning suppressions, and .csproj / Central Package Management rules.
---

# C# Style & Conventions (.NET)

Applies to **every** C# project in the repo — `src/`, `tools/`, and all test projects. There is no
"it's just a tool" or "it's just a test" exemption: `Directory.Build.props` turns
`TreatWarningsAsErrors`, `AnalysisMode=All`, `EnforceCodeStyleInBuild` and StyleCop on repo-wide, so
a space-indented test file is a **build failure** (`IDE0055`), not a nitpick.

`.editorconfig` is authoritative; all naming rules are `error` severity. Run
`dotnet format Autonomics.slnx` before every commit — if SA*/CA* errors remain after
formatting, fix them manually (never globally suppress). Then **verify**, and require `format exit=0`:
`dotnet format Autonomics.slnx --verify-no-changes > /tmp/fmt-verify.log 2>&1; echo "format exit=$?"` — never pipe it
(`| tail`, `| grep`): a pipeline reports the LAST command's status, so a failing verify reads as 0. Exit 2 = changes
still needed; read `/tmp/fmt-verify.log`.

## Naming

| Entity | Style | Example |
| :-- | :-- | :-- |
| Classes, methods, enums (general) | PascalCase | `public class ActivityStore` |
| Interfaces | IPascalCase | `public interface IActivityService` |
| Type parameters | TPascalCase | `public class List<TItem>` |
| Properties / public / static / const fields | PascalCase | `public const int DefaultMaxHeartRate = 185;` |
| Private/protected fields | \_camelCase | `private readonly int _maxHeartRate;` |
| Locals and parameters | camelCase | `void Method(string parameterName)` |

## Modern C# (enforced preferences)

- **File-scoped namespaces** (`IDE0160`); `using` directives **outside** the namespace (`IDE0065`).
- **Target-typed `new()`** when the type is apparent.
- **`ArgumentNullException.ThrowIfNull()`** for guard clauses.
- **Switch expressions** over switch statements where possible (`IDE0066`).
- **Primary constructors** are allowed for DI/initialization, never required (`.editorconfig` sets
  `csharp_style_prefer_primary_constructors = false`, so the analyzer never asks for them).
- Always specify **accessibility modifiers** (`IDE0040`).
- **Braces required** for all blocks, opening brace on a new line.
- Language **keywords over BCL types** (`string`, not `String`).
- **No `#region`**.

## File rules

- C# files use **LF** line endings, **tabs** (width 4), max line length **240**.
- Every file ends with **exactly one newline** (prevents SA1518); no trailing whitespace.
- YAML/JSON/XML use 2-space indentation.
- **Tabs apply to test files too.** The most common way to break the build in this repo is to write a
  new test class with 4-space indentation; every line then raises `IDE0055`. Check before committing:
  `grep -c '^    [^ ]' <file>` must be `0` for any `.cs` file.
  **Do not write this check as `grep -cP`.** macOS ships BSD grep, which has no `-P`: it exits 2
  with `invalid option -- P` and prints nothing, so the check passes on every file including
  space-indented ones. This pattern needs no PCRE — plain BRE matches it. A gate-script version of
  exactly this check silently no-opped through an entire model benchmark before anyone noticed.

## Project files (`.csproj`) & Central Package Management

CPM is enabled repo-wide (`ManagePackageVersionsCentrally` in `Directory.Packages.props`).

- **Versions live in `Directory.Packages.props` only.** `.csproj` gets a bare
  `<PackageReference Include="Microsoft.Extensions.Hosting" />` — **no `Version` attribute**. An
  inline version fails restore with `NU1008`; a reference with no central entry fails with `NU1010`.
- **Ignore `Version="..."` in any external tutorial, sample, or task prompt you are handed.** Generic
  .NET documentation always shows inline versions because most repos don't use CPM. This one does —
  the repo rule wins over the sample.
- **Adding a package is append-only.** Never delete or downgrade an existing `<PackageVersion>`;
  other projects reference it, and some carry comments recording a deliberate CVE or licensing pin.
- **New project ⇒ add it to `Autonomics.slnx`** in the matching `<Folder>` block.
- **Never put analyzer suppressions in `.csproj` or `Directory.Build.props`** (see Suppressions).
- Copy an existing sibling rather than inventing a project file: `tools/Autonomics.Seeder.Tests` is the
  canonical `tools/` test project, `src/Autonomics.Tests` the canonical `src/` one.

## Suppressions

**No new analyzer suppressions — fix the code.** Never weaken or exempt a rule in `.editorconfig` (neither a new
section nor adding files to an existing exemption), never add `#pragma warning disable`, `[SuppressMessage]`,
`[UnconditionalSuppressMessage]`, `<NoWarn>`, `<WarningsNotAsErrors>`, or any analyzer-disabling project property.
`make check` (`cs-suppressions`) enforces this mechanically on every added line and fails the build gate.

- **Fix the code instead of silencing the analyzer:**
  - CA1034 ("nested types should not be visible") → declare the union cases as top-level types (keep the base
    constructor `private protected` or `internal` to preserve the closed union).
  - CA1002 ("don't expose `List<T>`") → type the property as `IList<T>` / `IReadOnlyList<T>`.
  - CA2227 ("collection should be read-only") → `{ get; init; }` (satisfies CA2227 and CA1002).
  - CA2000 ("dispose objects before losing scope") → structure ownership (`using var` on the concrete handle before
    fluent calls, or transfer ownership explicitly) so Roslyn can prove disposal.
  - CA1054/CA1056 ("URI parameters/properties should not be strings") → use `Uri` or a non-URL parameter name.
- **If an analyzer truly cannot be satisfied without a suppression**, stop and ask the user. Only the user (through
  `/arg-process`) can approve a new suppression; implementers never add one on their own.
- Existing suppressions already committed before the rule took effect are grandfathered; removing or narrowing them is
  always allowed.

## Testing conventions

Naming and formatting rules above apply unchanged to test code. Everything else about tests — tiers,
frameworks, factory wiring, mocking strategy — lives in the **`csharp-testing`** skill; read it
rather than the summary that used to sit here, which drifted out of date.

Two rules worth repeating because they are build-breaking:

- Test methods are **PascalCase, no underscores** (`CA1707`); async tests end in **`Async`**.
- Test classes are **`public sealed`**, indented with **tabs**.
