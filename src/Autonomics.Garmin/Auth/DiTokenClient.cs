using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Auth;

/// <summary>The DI OAuth2 service ticket exchange (over the client ids in order) and the refresh grant of client.py.</summary>
public sealed class DiTokenClient
{
	private readonly HttpClient _client;
	private readonly TimeProvider _time;
	private readonly GarminEndpoints _endpoints;

	public DiTokenClient(HttpClient client, GarminEndpoints endpoints, TimeProvider time)
	{
		_client = client;
		_time = time;
		_endpoints = endpoints;
	}

	public async Task<DiReply> ExchangeAsync(string ticket, CancellationToken cancellationToken)
	{
		const string step = "di-exchange";
		var tried = 0;
		var blocked = false;
		var anyHttp = false;
		StepResult? blockStep = null;
		StepResult? outageStep = null;
		GarminResponse? last = null;
		foreach (var clientId in GarminEndpoints.DiClientIds)
		{
			tried++;
			var form = new Dictionary<string, string>
			{
				["client_id"] = clientId,
				["service_ticket"] = ticket,
				["grant_type"] = GarminEndpoints.DiGrantType,
				["service_url"] = GarminEndpoints.IosServiceUrl,
			};
			var response = await PostAsync(clientId, form, "application/json,text/html;q=0.9,*/*;q=0.8", cancellationToken).ConfigureAwait(false);
			last?.Dispose();
			last = response;
			anyHttp |= response.Status != 0;
			if (response.Status == 429)
			{
				return Fail(response, step, StepOutcome.RateLimited, tried);
			}

			if (response.IsSuccess && TryRead(response, out var access, out var refresh, out var expiresIn))
			{
				var tokens = new GarminTokenSet(access, refresh, Jwt.ReadClientId(access) ?? clientId, ExpiryOf(access, expiresIn, _time.GetUtcNow()));
				var reply = Success(response, step, tokens, tried, refresh is not null);
				response.Dispose();
				return reply;
			}

			var answer = response.Failure();
			blocked |= answer == StepOutcome.Blocked;
			if (answer == StepOutcome.Blocked)
			{
				// An outage-shaped block is remembered as the step an exchange of only outage blocks reads as; a challenge or an HTML 4xx block stays the reported step.
				if (GarminResponse.IsOutage(response.Status, response.Kind, response.CfMitigated))
				{
					outageStep = response.ToStep(step, StepOutcome.Blocked);
				}
				else
				{
					blockStep = response.ToStep(step, StepOutcome.Blocked);
				}
			}
		}

		var outcome = blocked ? StepOutcome.Blocked : anyHttp ? StepOutcome.Rejected : StepOutcome.Unexpected;
		var failed = Fail(last!, step, outcome, tried);
		var refusal = last!.Status is 400 or 401 or 403 && last.Kind == BodyKind.Json;
		last!.Dispose();

		// A block on any attempt wins: when a non-outage block answered, its step is reported so the outage rule never reads past it.
		// A JSON refusal that lands after an outage step reports the outage step, so the exchange reads as an Outage, not a block; Blocked stays only when no outage preceded the refusal.
		return blockStep is { } block
			? failed with { Step = block }
			: refusal && outageStep is { } outage
				? failed with { Step = outage }
				: failed;
	}

	public async Task<DiReply> RefreshAsync(GarminTokenSet tokens, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(tokens);
		const string step = "di-refresh";
		var clientId = tokens.ClientId;
		var form = new Dictionary<string, string>
		{
			["grant_type"] = "refresh_token",
			["client_id"] = clientId,
			["refresh_token"] = tokens.RefreshToken ?? string.Empty,
		};
		using var response = await PostAsync(clientId, form, "application/json", cancellationToken).ConfigureAwait(false);
		if (response.IsSuccess && TryRead(response, out var access, out var refresh, out var expiresIn))
		{
			var fresh = new GarminTokenSet(access, refresh ?? tokens.RefreshToken, Jwt.ReadClientId(access) ?? tokens.ClientId, ExpiryOf(access, expiresIn, _time.GetUtcNow()));
			return Success(response, step, fresh, 1, refresh is not null);
		}

		return Fail(response, step, response.Failure(), 1);
	}

	private static bool TryRead(GarminResponse response, out string access, out string? refresh, out long? expiresIn)
	{
		access = string.Empty;
		refresh = null;
		expiresIn = null;
		if (response.Json is not { ValueKind: JsonValueKind.Object } root || !root.TryGetProperty("access_token", out var token) || token.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(token.GetString()))
		{
			return false;
		}

		access = token.GetString()!;
		refresh = root.TryGetProperty("refresh_token", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
		expiresIn = root.TryGetProperty("expires_in", out var lifetime) && lifetime.ValueKind == JsonValueKind.Number && lifetime.TryGetInt64(out var seconds) ? seconds : null;
		return true;
	}

	private static DateTimeOffset ExpiryOf(string access, long? expiresIn, DateTimeOffset now)
	{
		return Jwt.ReadExpiry(access) ?? (expiresIn is >= 0 and <= 315_360_000 ? now.AddSeconds(expiresIn.Value) : now);
	}

	private static DiReply Success(GarminResponse response, string step, GarminTokenSet tokens, int tried, bool newRefresh)
	{
		var keys = response.Json!.Value.EnumerateObject().Select(p => p.Name).ToList();
		var clientId = tokens.ClientId;
		return new DiReply(response.ToStep(step, StepOutcome.Success), tokens, clientId, tried, keys, Jwt.Lifetime(tokens.AccessToken), Jwt.Lifetime(newRefresh ? tokens.RefreshToken : null), newRefresh);
	}

	private static DiReply Fail(GarminResponse response, string step, StepOutcome outcome, int tried) => new(response.ToStep(step, outcome), null, null, tried, [], "opaque", "opaque", false);

	private async Task<GarminResponse> PostAsync(string clientId, Dictionary<string, string> form, string accept, CancellationToken cancellationToken)
	{
		using var request = GarminResponse.CreateRequest(HttpMethod.Post, _endpoints.DiTokenUri);
		foreach (var (name, value) in GarminEndpoints.NativeHeaders())
		{
			request.Headers.TryAddWithoutValidation(name, value);
		}

		request.Headers.TryAddWithoutValidation("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(clientId + ":")));
		request.Headers.TryAddWithoutValidation("Accept", accept);
		request.Headers.TryAddWithoutValidation("Cache-Control", "no-cache");
		request.Content = new FormUrlEncodedContent(form);
		return await GarminResponse.SendAsync(_client, request, _time, cancellationToken).ConfigureAwait(false);
	}
}
