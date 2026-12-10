using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Auth;

/// <summary>One response read into memory. The text stays inside the protocol classes; only <see cref="ToStep"/> leaves them, and it carries no body.</summary>
internal sealed partial class GarminResponse : IDisposable
{
	private readonly JsonDocument? _json;

	private GarminResponse(int status, BodyKind kind, JsonDocument? json, string text, string? server, string? cfMitigated, long elapsedMs)
	{
		Status = status;
		Kind = kind;
		_json = json;
		Text = text;
		Server = server;
		CfMitigated = cfMitigated;
		ElapsedMs = elapsedMs;
	}

	public int Status { get; }

	public BodyKind Kind { get; }

	public JsonElement? Json => _json?.RootElement;

	public string? Server { get; }

	public string? CfMitigated { get; }

	public long ElapsedMs { get; }

	public bool IsSuccess => Status is >= 200 and < 300;

	private string Text { get; }

	public static HttpRequestMessage CreateRequest(HttpMethod method, Uri uri)
	{
		return new HttpRequestMessage(method, uri) { Version = HttpVersion.Version11, VersionPolicy = HttpVersionPolicy.RequestVersionExact };
	}

	public static async Task<GarminResponse> SendAsync(HttpClient client, HttpRequestMessage request, TimeProvider time, CancellationToken cancellationToken)
	{
		var started = time.GetTimestamp();
		try
		{
			using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
			var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
			var elapsed = (long)time.GetElapsedTime(started).TotalMilliseconds;
			var (kind, json) = Classify(text);
			return new GarminResponse((int)response.StatusCode, kind, json, text, Header(response.Headers, "server"), Header(response.Headers, "cf-mitigated"), elapsed);
		}
		catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
		{
			// A transport failure or the 30 s timeout: reported as status 0; the exception text is never printed.
			return new GarminResponse(0, BodyKind.Other, null, string.Empty, null, null, (long)time.GetElapsedTime(started).TotalMilliseconds);
		}
	}

	/// <summary>Maps a failed response to an outcome: 429, an HTML page or a cf-mitigated header (a challenge), then any other 4xx as rejected.</summary>
	/// <returns>The outcome for a response that is not a success.</returns>
	public StepOutcome Failure()
	{
		if (Status == 429)
		{
			return StepOutcome.RateLimited;
		}

		if (CfMitigated is not null || (Kind == BodyKind.Html && Status >= 400))
		{
			return StepOutcome.Blocked;
		}

		return Status is >= 400 and < 500 ? StepOutcome.Rejected : StepOutcome.Unexpected;
	}

	public StepResult ToStep(string step, StepOutcome outcome, string? result = null)
	{
		var safeResult = result is not null && ResultPattern().IsMatch(result) ? result : null;
		return new StepResult(step, outcome, Status, Kind, safeResult, Sanitize(Server), Sanitize(CfMitigated), ElapsedMs, Kind == BodyKind.Html ? Title(Text) : null);
	}

	public void Dispose() => _json?.Dispose();

	[GeneratedRegex("^[A-Z_]{1,40}$")]
	private static partial Regex ResultPattern();

	[GeneratedRegex("^[A-Za-z0-9 .,:!?()_-]{1,60}$")]
	private static partial Regex TitleSafePattern();

	[GeneratedRegex("<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
	private static partial Regex TitlePattern();

	private static (BodyKind Kind, JsonDocument? Json) Classify(string text)
	{
		var trimmed = text.TrimStart();
		if (trimmed.Length > 0 && trimmed[0] == '<')
		{
			return (BodyKind.Html, null);
		}

		try
		{
			return (BodyKind.Json, JsonDocument.Parse(text));
		}
		catch (JsonException)
		{
			return (BodyKind.Other, null);
		}
	}

	private static string? Header(HttpResponseHeaders headers, string name) => headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;

	private static string? Sanitize(string? value)
	{
		if (value is null)
		{
			return null;
		}

		var printable = new string([.. value.Where(c => c is >= ' ' and <= '~')]);
		return printable.Length is > 0 and <= 40 ? printable : "other";
	}

	private static string? Title(string html)
	{
		var match = TitlePattern().Match(html);
		if (!match.Success)
		{
			return null;
		}

		// Free text from a challenge page could carry anything (even an e-mail address): only a plain phrase is printed.
		var title = match.Groups[1].Value.Trim();
		return TitleSafePattern().IsMatch(title) ? title : "other";
	}
}
