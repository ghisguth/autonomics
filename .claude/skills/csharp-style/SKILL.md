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

Order of preference: **fix the code → centralize an inapplicable rule in `.editorconfig` → local
`#pragma` with a specific reason.** Never reach for a pragma before checking the first two.

- **Verify the suppression is load-bearing before adding it.** Build *without* it first; if the
  warning doesn't fire, don't add the pragma. Dead suppressions accumulate fast. Notably **CA1812
  never fires in an assembly with `InternalsVisibleTo`** (the attribute disables it assembly-wide), so a CA1812
  suppression in such a project is always dead.
- **Prefer fixing** — many CA rules are fixable, not suppressible:
  - CA1002 ("don't expose `List<T>`") → type the property as `IList<T>` / `IReadOnlyList<T>`.
  - CA2227 ("collection should be read-only") → `{ get; init; }` (satisfies CA2227 *and* CA1002,
    still works with object initializers and System.Text.Json). Use a plain `set` + a narrow,
    specific suppression only when the property is reassigned after construction.
- **Categorically-inapplicable rules belong in `.editorconfig`, scoped, with a comment** — not a
  per-file pragma copied onto every type. Example: **CA1515** ("make public types internal") is a
  *library* rule; this repo ships only apps/tools/tests, so it is set to `none` in `.editorconfig`
  with a justifying comment. This is the only acceptable "broad" suppression: a rule that is wrong
  for the project, disabled once, with a reason — not a blanket dodge of a fixable warning.
- **Otherwise: a local `#pragma`/`[SuppressMessage]` with a *specific* justification.** Scope it as
  tightly as possible (one statement or one member, with matching `restore`). The reason must say
  *why this instance is correct* — `// Reason: reassigned wholesale in ApplyZoneProfile()`, not
  boilerplate like `// Needed for JsonSerializer` pasted onto a property that doesn't need it.
- **Never** put suppressions in the project file / `Directory.Build.props`.

## Testing conventions

Naming and formatting rules above apply unchanged to test code. Everything else about tests — tiers,
frameworks, factory wiring, mocking strategy — lives in the **`csharp-testing`** skill; read it
rather than the summary that used to sit here, which drifted out of date.

Two rules worth repeating because they are build-breaking:

- Test methods are **PascalCase, no underscores** (`CA1707`); async tests end in **`Async`**.
- Test classes are **`public sealed`**, indented with **tabs**.
