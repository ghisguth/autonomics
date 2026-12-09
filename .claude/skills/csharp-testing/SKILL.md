---
name: csharp-testing
description: Use when writing or fixing any backend C# test project — src/*.Tests (unit), src/Autonomics.ComponentTests (in-process WebApplicationFactory), src/Autonomics.EndToEndTests (black-box HTTP against the deployed app), or a tools/*.Tests / tools/*.ComponentTests project for a CLI tool — covering xUnit v3 + MTP, Shouldly, NSubstitute, scaffolding a new test project, factory wiring, composition-root testing, fake Garmin, and the E2E capture→mutate→verify→restore contract. Adapted from LetUsCook.
---

# C# Backend Testing (xUnit v3 + MTP)

Three tiers for the app under `src/`, plus a fourth pattern for CLI tools under `tools/`. Pick the tier by what you are
proving; don't push a test up or down the pyramid. Coding style (naming, formatting, idioms) is the **`csharp-style`**
skill — this skill is only about the test tiers.

```
unit                          component                          end-to-end
mocked deps, 1 class           whole app in-process, fake DB      real deployed app in k3s
src/*.Tests                    src/Autonomics.ComponentTests      src/Autonomics.EndToEndTests
make test                      make test                          make e2e (skaffold verify)
```

## Shared conventions (all tiers)

- **Framework:** xUnit **v3** on **Microsoft.Testing.Platform (MTP)**. Plain `dotnet test --filter …` does **not**
  work; use MTP options (`dotnet test --help`, e.g. `-- --filter-method <name>`). Most of the time run the project.
- **Assertions: Shouldly** (`result.ShouldBe(expected)`, `.ShouldBeOfType<T>()`, `.ShouldNotBeNull()`). **Mocking:
  NSubstitute** (`Substitute.For<IFoo>()`). Both are global usings in each project's `Usings.cs`.
- **Test classes are `public sealed`.** Test methods are **PascalCase, no underscores**; async tests end in
  **`Async`** and describe behaviour: `GetStatusShouldReportBothDatabasesAsync`.
- **`[Fact]`** for single cases, `[Theory]`/`[InlineData]` for parameterized. AAA comments (`// Arrange` / `// Act` /
  `// Assert`) as in the file you are editing.
- **Time:** inject `TimeProvider`; tests use `FakeTimeProvider` (`Microsoft.Extensions.TimeProvider.Testing`). Never
  `DateTime.Now`/`UtcNow` in code under test — the POC's `today()` calls made every report untestable.
- **Cancellation:** pass **`TestContext.Current.CancellationToken`** to every async framework/HTTP call.
- **Disposal:** `await using` factories, `using` clients and **every** `HttpResponseMessage`.
- **No real external calls:** Garmin is always faked (a stub `HttpMessageHandler` in unit tests, `MockGarmin` in
  component and end-to-end tests). A test that needs the network to pass is a broken test.
- **No personal data in fixtures:** samples come from `resources/samples/` (scrubbed) or are hand-written.
- **Clean tree invariant (tests never write into the repository):** a test run leaves `git status --porcelain` empty
  (`make check-task` verifies). Only three shapes are permitted:
  1) **Baseline (snapshot / pin / golden) test:** the committed baseline is read-only. Actual output is written to
     `Path.Combine(Path.GetTempPath(), "autonomics-tests", <file>)`, compared, and on mismatch or missing baseline the
     test **fails** with the diff summary and the exact acceptance command `cp <temp path> <repo path>`. Never
     auto-create or use `UPDATE_SNAPSHOTS` flags; call `BaselineFile.Verify(actual, repoRelativePath)` from
     `Autonomics.Testing`.
  2) **Measurement / report generator:** not a test. It runs as a `tools/` CLI or Python script behind a `make`
     target, committed deliberately by its owner.
  3) **Gate-only test:** may write to `Path.GetTempPath()` only; never under the repo root; never a hard-coded `/tmp`.

## Unit tier — `src/Autonomics.Tests` and `src/<Library>.Tests`

One class under test, every dependency mocked. Fast (seconds). Use for calculators (Readiness Throttle, rollups,
run classification), parsers (Garmin payloads, FIT scalars, FitIndex CSV), mappers, middleware, controller logic.
Each library has its own test project (`Autonomics.Garmin.Tests`, `Autonomics.Analytics.Tests`, ...); API-level
units live in `Autonomics.Tests`.

- Mock collaborators with NSubstitute; stub with `.Returns(…)`.
- Controllers: construct directly with a context —
  `new StatusController(mock) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } }`.
- Keep it **dependency-free**: no DI container, no host bootstrap.
- Wire-contract tests live here (DTO shapes against `wireContract.json` and golden payloads) — run them after any DTO
  change.
- Run: `make test` or `dotnet test src/Autonomics.Tests/Autonomics.Tests.csproj`.

## Component tier — `src/Autonomics.ComponentTests`

The **real** app booted in-process via `WebApplicationFactory<Program>` and exercised over an in-memory `HttpClient` —
real routing, path base, middleware, controllers, serializers.

- `AutonomicsWebApplicationFactory` gives every connection string a dummy value so the **real** EF registration runs,
  then swaps only the EF provider for **EF in-memory**, removes the Npgsql health checks and `IHostedService`s, and
  points the Garmin client at a fake handler. Seed through `factory.Services` after the host is built, never inside
  `ConfigureTestServices` with `BuildServiceProvider()`.
- Cover both URL shapes the cluster sees: `/autonomics/api/...` (path base) and `/api/...`.

```csharp
await using var factory = new AutonomicsWebApplicationFactory();
using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
{
	BaseAddress = new Uri("https://localhost"),
});
using var response = await client.GetAsync(new Uri("/autonomics/api/status", UriKind.Relative),
	TestContext.Current.CancellationToken);
response.StatusCode.ShouldBe(HttpStatusCode.OK);
var json = await response.Content.ReadFromJsonAsync<JsonObject>(TestContext.Current.CancellationToken);
```
- Assert real payload shapes with `System.Text.Json.Nodes` (`JsonArray`/`JsonObject`), not just status codes. Name
  tests for what they assert.
- Run: `make test` (it also runs in the deploy script's test stage, blocking deploy).

## End-to-end tier — `src/Autonomics.EndToEndTests`

Black-box HTTP against the **real deployed app** (real Postgres + blob DB, `MockGarmin` as the Garmin backend), run
**in-cluster as a `skaffold verify` Job** after deploy. No app internals — only HTTP.

- Base URL from `TEST_SERVER_URL` (default `https://localhost:5201`); `TEST_INSECURE_TLS=true` accepts the dev cert.
- The project sets `IsTestProject` and `IsTestingPlatformApplication` to false unless `EndToEndTestsEnabled=true`, so
  `dotnet test` skips it; it has its own Dockerfile.
- **Mutating contract — capture → mutate → verify → restore-in-`finally`.** The shared DB must be left exactly as
  found:
```csharp
using var getResponse = await client.GetAsync("api/settings", token);
var original = await getResponse.Content.ReadFromJsonAsync<JsonObject>(token);
try
{
	// mutate, PUT, then GET-and-verify the change landed
}
finally
{
	using var restore = await client.PutAsJsonAsync("api/settings", original, token);
	restore.EnsureSuccessStatusCode(); // ALWAYS restore
}
```
- For create/delete flows use sentinels (a date far outside real data, a marked test row) — never mutate real data,
  and never hard-code resource ids: create the sentinel, read back its real id, assert against that.
- Parallelism is disabled assembly-wide (`[assembly: CollectionBehavior(DisableTestParallelization = true)]`).
- Run: `make e2e` (rancher-desktop) or `make e2e-prod` (only with the user's go-ahead).

## CLI-tool tier — `tools/<Tool>.Tests` and `tools/<Tool>.ComponentTests`

Console apps under `tools/` follow the same two inner tiers, with the Generic Host standing in for
`WebApplicationFactory`. Load `dotnet-cli-tools` only if you are also changing the tool's host wiring.

**Scaffolding a new test project — do this first, and mechanically:**

1. Copy `tools/Autonomics.Seeder.Tests/Autonomics.Seeder.Tests.csproj` as the starting point. It has the right shape:
   `<OutputType>Exe</OutputType>`, `<IsPackable>false</IsPackable>`, and the repo's package set (`xunit.v3.mtp-v2`,
   `Microsoft.NET.Test.Sdk`, `Shouldly`, `NSubstitute`, `Microsoft.Testing.Extensions.CodeCoverage`) with **no inline
   versions**. Do not reach for `xunit` 2.x or `xunit.runner.visualstudio` — this repo is xUnit **v3 on MTP**.
2. Add a `<ProjectReference>` to the tool being tested (and, because `DisableTransitiveProjectReferences` is on, to
   every project whose types the tests use directly). A missing reference produces a wall of `CS0246` for types that
   plainly exist — check this before blaming the code.
3. **Register both projects in `Autonomics.slnx`** under the `/tools/` folder. Unregistered test projects never run.
4. Give the tool `InternalsVisibleTo` for both test assemblies via an `<AssemblyAttribute>` item —
   `System.Runtime.CompilerServices.InternalsVisibleTo` with `<_Parameter1>`.

**Component tests must exercise the real composition root.** Building a fresh `Host.CreateApplicationBuilder()` inside
the test and hand-registering services proves only that your test file compiles. Make the root reachable — have
`Program.cs` delegate to a factory the test can call:

```csharp
// ComponentTests: build the SHIPPED graph, then swap only the outermost dependency.
var builder = SeederHostBuilderFactory.Create(["seed", "--dry-run"]);
builder.Services.RemoveAll<ISeederCommand>();
builder.Services.AddSingleton<ISeederCommand>(new FakeCommand("seed"));

using var host = builder.Build();
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)); // never hang the suite
await host.StartAsync(cts.Token);
await host.WaitForShutdownAsync(cts.Token);
```

Assert on things that regress silently: that options bound from the CLI syntax land on the options object, that the
exit code is what the process will return, and that every registration resolves.

**Mocking `HttpClient`:** `HttpMessageHandler.SendAsync` is `protected`, so NSubstitute cannot substitute it. Write a
small stub handler that records request URIs and returns canned responses, and assert against the recorded URIs.
Substituting `IHttpClientFactory` without configuring a return value yields a test that passes only because execution
never reaches the HTTP call — a tautology, not coverage.

## Before committing test changes

- `dotnet build` (analyzers run with `AnalysisMode=All` + `TreatWarningsAsErrors`) — tests get the same rules.
- `make test` runs **unit + component only**.
- `make e2e` for changes touching the deployed contract (needs the local deployment).
- `make format`, then verify unpiped:
  `dotnet format Autonomics.slnx --verify-no-changes > /tmp/fmt-verify.log 2>&1; echo "format exit=$?"` must
  print `format exit=0` (a pipeline reports the LAST command's status).
- Never commit known-failing tests.
