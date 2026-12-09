---
name: dotnet-cli-tools
description: Use when writing, refactoring, or debugging a .NET console app under tools/ (Seeder, MockGarmin, future importers) — Generic Host bootstrap, DI/options wiring, the stdout and exit-code contract, IHttpClientFactory with custom handlers, and golden-output regression checks.
---

# .NET CLI Tools (`tools/`)

Tools under `tools/` are **called by scripts and CI**, not by humans reading a terminal. Their exit
code and their `stdout` bytes are a public contract.

**This skill is self-contained for host wiring and CLI behaviour — you do not need another skill to
finish that work.** Load `csharp-testing` only when you actually start writing test projects, and
`csharp-style` only if the build reports an `SA*`/`CA*`/`IDE*` error you can't place.

## The contract (verify these, don't assume them)

| Invariant | Why it breaks | How to check |
| :-- | :-- | :-- |
| Non-zero exit on failure | `await host.RunAsync()` throws away the `BackgroundService`'s result | `<exe> /nonexistent.csv; echo $?` → `1` |
| No framework chatter on `stdout` | `Host.CreateApplicationBuilder` installs a console logger at `Information` | `<exe> … \| grep -c 'Hosting environment'` → `0` |
| Argument syntax preserved | Callers hard-code the old flags | `grep -rn '<ToolName>' tools/ Makefile` |
| Output bytes unchanged | Refactors silently reword or reorder lines | golden diff, below |

## Golden-output regression — capture *before* you change anything

You cannot verify "output is unchanged" without a reference. Capture one from `main` first; it costs
30 seconds and it is the only check that catches reordered, duplicated, or downgraded output.

```bash
# 1. BEFORE touching code, from a clean checkout of main:
dotnet build tools/<Tool>/<Tool>.csproj -c Release
EXE=tools/<Tool>/bin/Release/net11.0/<Tool>
"$EXE" /nonexistent/path.csv > /tmp/golden.out 2>/tmp/golden.err; echo "exit=$?"
shasum /tmp/golden.out

# 2. AFTER the refactor, same commands, then:
diff <(sed 's/\x1b\[[0-9;]*m//g' /tmp/golden.out) <(sed 's/\x1b\[[0-9;]*m//g' /tmp/after.out)
```

Cover at least: a missing input file (exit 1), a *differently* named missing file (proves the
positional argument is actually read), each legacy flag, and one success path.

## Host bootstrap — the shape that works here

Keep `Program.cs` trivial and put the graph in a factory so component tests can build the **same**
graph (see `csharp-testing`).

```csharp
// Program.cs — top-level, no logic.
var builder = ToolHostBuilderFactory.Create(args);
var host = builder.Build();

// Resolve BEFORE RunAsync(): RunAsync disposes the provider on shutdown.
var hostedService = host.Services.GetRequiredService<ToolHostedService>();
await host.RunAsync().ConfigureAwait(false);
return hostedService.ExitCode;   // <-- the contract
```

```csharp
// ToolHostBuilderFactory.cs
public static HostApplicationBuilder Create(string[] args)
{
	var builder = Host.CreateApplicationBuilder(args);

	// Legacy CLI syntax → configuration keys → options binding.
	builder.Configuration.AddInMemoryCollection(CommandLineArgumentParser.Parse(args));
	builder.Services.Configure<ToolOptions>(builder.Configuration.GetSection(ToolOptions.SectionName));

	var debug = args.Contains("--debug", StringComparer.OrdinalIgnoreCase);
	builder.Logging.ClearProviders();
	builder.Logging.AddConsole();
	builder.Logging.SetMinimumLevel(debug ? LogLevel.Debug : LogLevel.Error);
	builder.Logging.AddFilter("Microsoft", LogLevel.Warning);   // keeps Hosting/Lifetime off stdout

	builder.Services.AddSingleton<IRichConsole, RichConsole>();

	builder.Services.AddHttpClient<IToolService, ToolService>((sp, client) =>
		{
			var options = sp.GetRequiredService<IOptions<ToolOptions>>().Value;
			client.BaseAddress = new Uri(options.ApiBaseUrl.ToString().TrimEnd('/') + "/");
		})
		.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
		{
			ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
		});

	// Singleton + delegate so Program.cs can read ExitCode back off the same instance.
	builder.Services.AddSingleton<ToolHostedService>();
	builder.Services.AddHostedService(sp => sp.GetRequiredService<ToolHostedService>());

	return builder;
}
```

```csharp
// ToolHostedService.cs
public sealed class ToolHostedService(
	IToolService toolService,
	IHostApplicationLifetime lifetime,
	ILogger<ToolHostedService> logger) : BackgroundService
{
	public int ExitCode { get; private set; } = 1;   // fail-closed

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			ExitCode = await toolService.RunAsync(stoppingToken).ConfigureAwait(false);
		}
		catch (Exception ex) when (ex is InvalidOperationException or IOException or HttpRequestException)
		{
			logger.LogError(ex, "Tool failed.");
			ExitCode = 1;
		}
		finally
		{
			lifetime.StopApplication();   // without this the process hangs forever
		}
	}
}
```

## Logging: `AddFilter("Microsoft", …)`, not just `SetMinimumLevel`

`SetMinimumLevel(Error)` keeps the default path clean, but the moment `--debug` lowers it to `Debug`
the framework's own `Microsoft.Extensions.Hosting.Internal.Host` and `Microsoft.Hosting.Lifetime`
categories start writing to `stdout` too. Raise the app's verbosity **and** pin the framework's:

```csharp
builder.Logging.SetMinimumLevel(debug ? LogLevel.Debug : LogLevel.Error);
builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
```

`ClearProviders()` before `AddConsole()` is also required — otherwise you get two console providers
and duplicated lines.

## Output separation

- **User output → `Autonomics.Console.RichConsole`** (`WriteTitle`, `WriteLine`, `WriteBadge`,
  `StartSpinner`). It owns the ANSI styling the golden files encode. Do **not** substitute
  `Console.WriteLine` — generic .NET tutorials say to, but this repo has a console abstraction.
- **Diagnostics → `ILogger`.** Never *move* an existing user-facing line to `logger.LogInformation`;
  at the default `Error` level it silently disappears from `stdout`, which is a regression even
  though nothing crashes.
- **Print each banner and badge exactly once.** If logic moves from `Program.cs` into a service,
  delete the original call — printing from both is the classic double-output bug.

## Options binding — the failure modes

- `Configure<T>(configuration.GetSection("Name"))` binds a section. `Configure<T>(configuration)`
  binds the **root** and will silently pick up nothing.
- `AddSingleton(optionsInstance)` is **not** options binding. Consumers inject `IOptions<T>`; a bare
  `T` registration leaves them with defaults and the CLI arguments never arrive.
- `Host.CreateApplicationBuilder(args)` adds the stock command-line provider, which understands
  `--key value` and `--key=value` only. Colon-delimited legacy syntax (`--model-path:VALUE`) needs
  your own parser feeding `AddInMemoryCollection`.

## DI anti-patterns (seen in LetUsCook, the project these tools are modelled on)

- **`builder.Services.BuildServiceProvider()` inside a configure lambda** (`ASP0000`). It builds a
  throwaway container; the singletons you resolve are not the ones the app uses. Take
  `(IServiceProvider sp, …)` in the lambda overload instead.
- **Registering the same service twice** — e.g. `AddHttpClient<IFoo, Foo>(…)` *and*
  `AddSingleton<IFoo, Foo>()`. The last registration wins, the typed client's `BaseAddress` lambda
  never runs, and the tool dies with *"An invalid request URI was provided. Either the request URI
  must be an absolute URI or BaseAddress must be set."*
- **`AddHttpClient<TInterface>(…)` on an interface with no implementation type.** The configuration
  callback never applies.
- **Unnamed/plain `HttpClient` singletons** built over a hand-made handler. This discards
  `IHttpClientFactory` entirely, leaks the handler, and loses the SSL-bypass configuration these
  tools need to reach `https://localhost:5201`.

## Before you call it done

```bash
dotnet build Autonomics.slnx                       # 0 warnings, 0 errors
dotnet test  Autonomics.slnx                       # never pass --nologo (breaks MTP discovery)
dotnet format Autonomics.slnx
dotnet format Autonomics.slnx --verify-no-changes > /tmp/fmt-verify.log 2>&1; echo "format exit=$?"   # expect "format exit=0"; never pipe it
<exe> /nonexistent/path.csv; echo "exit=$?"       # expect 1
<exe> /nonexistent/path.csv | grep -c 'Hosting environment'   # expect 0
diff golden.out after.out                         # expect empty
```
