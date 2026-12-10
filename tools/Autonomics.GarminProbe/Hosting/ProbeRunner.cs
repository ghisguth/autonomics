using Autonomics.Console;
using Autonomics.Garmin.Auth;

namespace Autonomics.GarminProbe.Hosting;

/// <summary>Runs the probe: the guards first (no <see cref="HttpClient"/> exists before them), then the steps, stopping at the first one that fails, then the evidence block. Tokens stay in memory.</summary>
public sealed class ProbeRunner
{
	private readonly ProbeCommandLine _command;
	private readonly IProbeTerminal _terminal;
	private readonly IRichConsole _console;
	private readonly HttpMessageHandler _handler;
	private readonly TimeProvider _time;
	private readonly GarminEndpoints _endpoints = new(new GarminBaseUrls { Sso = new Uri("https://sso.garmin.com"), DiAuth = new Uri("https://diauth.garmin.com"), ConnectApi = new Uri("https://connectapi.garmin.com") });

	public ProbeRunner(ProbeCommandLine command, IProbeTerminal terminal, IRichConsole console, HttpMessageHandler handler, TimeProvider time)
	{
		_command = command;
		_terminal = terminal;
		_console = console;
		_handler = handler;
		_time = time;
	}

	public async Task<int> RunAsync(CancellationToken cancellationToken)
	{
		if (_command.Mode is null)
		{
			_console.WriteLine(ProbeCommandLine.Usage);
			return 1;
		}

		if (!_terminal.IsInteractive)
		{
			_console.WriteLine("garmin-probe needs an interactive terminal (run it with docker run -it); nothing was sent.");
			return 1;
		}

		_console.WriteLine("This contacts the real Garmin service once. The e-mail, password, MFA code and tokens are never printed or stored.");
		if (_terminal.ReadLine("Type yes to continue: ")?.Trim() != "yes")
		{
			_console.WriteLine("Not confirmed; nothing was sent.");
			return 1;
		}

		var evidence = new EvidenceBlock();
		evidence.AddHeader(_command.Mode, _time.GetUtcNow());
		string verdict;
		string at;
		if (_command.Mode == "refresh")
		{
			var tokens = ReadTokenFile();
			if (tokens is null)
			{
				return 1;
			}

			using var client = CreateClient();
			(verdict, at) = await RefreshModeAsync(client, tokens, evidence, cancellationToken).ConfigureAwait(false);
		}
		else
		{
			var email = _terminal.ReadSecret("Garmin e-mail (hidden): ");
			var password = _terminal.ReadSecret("Garmin password (hidden): ");
			if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
			{
				_console.WriteLine("No e-mail or password was typed; nothing was sent.");
				return 1;
			}

			using var client = CreateClient();
			(verdict, at) = await LoginModeAsync(client, email, password, evidence, cancellationToken).ConfigureAwait(false);
		}

		evidence.AddVerdict(verdict, at);
		evidence.WriteTo(_console);
		return verdict == "GO" ? 0 : 1;
	}

	private static string VerdictOf(StepOutcome outcome) => outcome switch
	{
		StepOutcome.Success => "GO",
		StepOutcome.Blocked => "BLOCKED",
		StepOutcome.RateLimited => "RATE_LIMITED",
		StepOutcome.InvalidCredentials => "CREDENTIALS",
		StepOutcome.Rejected => "REJECTED",
		StepOutcome.MfaRequired => "ERROR",
		StepOutcome.Unexpected => "ERROR",
		_ => "ERROR",
	};

	private HttpClient CreateClient() => GarminHttp.CreateClient(_handler);

	private GarminTokenSet? ReadTokenFile()
	{
		string json;
		try
		{
			json = File.ReadAllText(_command.TokensPath!);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			_console.WriteLine("The token file could not be read; nothing was sent.");
			return null;
		}

		var tokens = PocTokenFile.TryParse(json, _time.GetUtcNow());
		if (tokens is null || string.IsNullOrEmpty(tokens.RefreshToken) || string.IsNullOrEmpty(tokens.ClientId))
		{
			_console.WriteLine("The token file is not garminconnect token JSON with a refresh token and client id; nothing was sent.");
			return null;
		}

		return tokens;
	}

	private async Task<(string Verdict, string At)> LoginModeAsync(HttpClient client, string email, string password, EvidenceBlock evidence, CancellationToken cancellationToken)
	{
		var login = new MobileSsoLogin(client, _endpoints, _time);
		var reply = await login.LoginAsync(email, password, cancellationToken).ConfigureAwait(false);
		evidence.AddStep(reply.Step);
		if (reply.Step.Outcome == StepOutcome.MfaRequired)
		{
			var code = _terminal.ReadSecret("MFA code (hidden): ");
			if (string.IsNullOrEmpty(code))
			{
				return ("ERROR", "mfa-verify");
			}

			reply = await login.VerifyMfaAsync(reply.MfaMethod ?? "email", code, cancellationToken).ConfigureAwait(false);
			evidence.AddStep(reply.Step);
		}

		if (reply.Step.Outcome != StepOutcome.Success || reply.Ticket is null)
		{
			return (VerdictOf(reply.Step.Outcome), reply.Step.Step);
		}

		var di = new DiTokenClient(client, _endpoints, _time);
		var exchange = await di.ExchangeAsync(reply.Ticket, cancellationToken).ConfigureAwait(false);
		evidence.AddDi(exchange);
		if (exchange.Step.Outcome != StepOutcome.Success || exchange.Tokens is null)
		{
			return (VerdictOf(exchange.Step.Outcome), exchange.Step.Step);
		}

		return await ApiAndRefreshAsync(client, exchange.Tokens, evidence, tolerateExpiredAccess: false, cancellationToken).ConfigureAwait(false);
	}

	private Task<(string Verdict, string At)> RefreshModeAsync(HttpClient client, GarminTokenSet tokens, EvidenceBlock evidence, CancellationToken cancellationToken)
	{
		return ApiAndRefreshAsync(client, tokens, evidence, tolerateExpiredAccess: true, cancellationToken);
	}

	private async Task<(string Verdict, string At)> ApiAndRefreshAsync(HttpClient client, GarminTokenSet tokens, EvidenceBlock evidence, bool tolerateExpiredAccess, CancellationToken cancellationToken)
	{
		var api = new ConnectCheck(client, _endpoints, _time);
		var first = await api.GetSocialProfileAsync(tokens, cancellationToken).ConfigureAwait(false);
		evidence.AddStep(first);

		// A stored access token is usually expired (garminconnect refreshes on a 401), so in refresh mode a rejected first call is evidence, not the end.
		var expired = tolerateExpiredAccess && first.Outcome == StepOutcome.Rejected;
		if (first.Outcome != StepOutcome.Success && !expired)
		{
			return (VerdictOf(first.Outcome), first.Step);
		}

		var refreshed = await new DiTokenClient(client, _endpoints, _time).RefreshAsync(tokens, cancellationToken).ConfigureAwait(false);
		evidence.AddDi(refreshed);
		if (refreshed.Step.Outcome != StepOutcome.Success || refreshed.Tokens is null)
		{
			return (VerdictOf(refreshed.Step.Outcome), refreshed.Step.Step);
		}

		var second = await api.GetSocialProfileAsync(refreshed.Tokens, cancellationToken).ConfigureAwait(false);
		evidence.AddStep(second);
		return (VerdictOf(second.Outcome), second.Step);
	}
}
