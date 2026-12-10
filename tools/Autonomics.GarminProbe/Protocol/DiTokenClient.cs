using System.Text;
using System.Text.Json;

namespace Autonomics.GarminProbe.Protocol;

/// <summary>The DI OAuth2 service ticket exchange (over the client ids in order) and the refresh grant of client.py.</summary>
public sealed class DiTokenClient
{
	private readonly HttpClient _client;
	private readonly TimeProvider _time;

	public DiTokenClient(HttpClient client, TimeProvider time)
	{
		_client = client;
		_time = time;
	}

	public async Task<DiReply> ExchangeAsync(string ticket, CancellationToken cancellationToken)
	{
		const string step = "di-exchange";
		var tried = 0;
		var blocked = false;
		var anyHttp = false;
		ProbeResponse? last = null;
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

			if (response.IsSuccess && TryRead(response, out var access, out var refresh))
			{
				var tokens = new TokenSet(access, refresh, Jwt.ReadClientId(access) ?? clientId);
				var reply = Success(response, step, tokens, tried, refresh is not null);
				response.Dispose();
				return reply;
			}

			blocked |= response.Failure() == StepOutcome.Blocked;
		}

		var outcome = blocked ? StepOutcome.Blocked : anyHttp ? StepOutcome.Rejected : StepOutcome.Unexpected;
		var failed = Fail(last!, step, outcome, tried);
		last!.Dispose();
		return failed;
	}

	public async Task<DiReply> RefreshAsync(TokenSet tokens, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(tokens);
		const string step = "di-refresh";
		var clientId = tokens.ClientId ?? string.Empty;
		var form = new Dictionary<string, string>
		{
			["grant_type"] = "refresh_token",
			["client_id"] = clientId,
			["refresh_token"] = tokens.RefreshToken ?? string.Empty,
		};
		using var response = await PostAsync(clientId, form, "application/json", cancellationToken).ConfigureAwait(false);
		if (response.IsSuccess && TryRead(response, out var access, out var refresh))
		{
			var fresh = new TokenSet(access, refresh ?? tokens.RefreshToken, Jwt.ReadClientId(access) ?? tokens.ClientId);
			return Success(response, step, fresh, 1, refresh is not null);
		}

		return Fail(response, step, response.Failure(), 1);
	}

	private static bool TryRead(ProbeResponse response, out string access, out string? refresh)
	{
		access = string.Empty;
		refresh = null;
		if (response.Json is not { ValueKind: JsonValueKind.Object } root || !root.TryGetProperty("access_token", out var token) || token.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(token.GetString()))
		{
			return false;
		}

		access = token.GetString()!;
		refresh = root.TryGetProperty("refresh_token", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
		return true;
	}

	private static DiReply Success(ProbeResponse response, string step, TokenSet tokens, int tried, bool newRefresh)
	{
		var keys = response.Json!.Value.EnumerateObject().Select(p => p.Name).ToList();
		var clientId = tokens.ClientId;
		return new DiReply(response.ToStep(step, StepOutcome.Success), tokens, clientId, tried, keys, Jwt.Lifetime(tokens.AccessToken), Jwt.Lifetime(newRefresh ? tokens.RefreshToken : null), newRefresh);
	}

	private static DiReply Fail(ProbeResponse response, string step, StepOutcome outcome, int tried) => new(response.ToStep(step, outcome), null, null, tried, [], "opaque", "opaque", false);

	private async Task<ProbeResponse> PostAsync(string clientId, Dictionary<string, string> form, string accept, CancellationToken cancellationToken)
	{
		using var request = ProbeResponse.CreateRequest(HttpMethod.Post, GarminEndpoints.DiTokenUri);
		foreach (var (name, value) in GarminEndpoints.NativeHeaders())
		{
			request.Headers.TryAddWithoutValidation(name, value);
		}

		request.Headers.TryAddWithoutValidation("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(clientId + ":")));
		request.Headers.TryAddWithoutValidation("Accept", accept);
		request.Headers.TryAddWithoutValidation("Cache-Control", "no-cache");
		request.Content = new FormUrlEncodedContent(form);
		return await ProbeResponse.SendAsync(_client, request, _time, cancellationToken).ConfigureAwait(false);
	}
}
