using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Auth;

/// <summary>One Connect API call (GET socialProfile) that proves a token works. It reports the status and whether the body is a JSON object, nothing else.</summary>
public sealed class ConnectCheck
{
	private readonly HttpClient _client;
	private readonly TimeProvider _time;
	private readonly GarminEndpoints _endpoints;

	public ConnectCheck(HttpClient client, GarminEndpoints endpoints, TimeProvider time)
	{
		_client = client;
		_time = time;
		_endpoints = endpoints;
	}

	public async Task<StepResult> GetSocialProfileAsync(GarminTokenSet tokens, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(tokens);
		const string step = "api-get";
		using var request = GarminResponse.CreateRequest(HttpMethod.Get, _endpoints.SocialProfileUri);
		foreach (var (name, value) in GarminEndpoints.NativeHeaders())
		{
			request.Headers.TryAddWithoutValidation(name, value);
		}

		request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + tokens.AccessToken);
		request.Headers.TryAddWithoutValidation("Accept", "application/json");

		using var response = await GarminResponse.SendAsync(_client, request, _time, cancellationToken).ConfigureAwait(false);
		if (response.IsSuccess)
		{
			return response.ToStep(step, response.Json is { ValueKind: JsonValueKind.Object } ? StepOutcome.Success : StepOutcome.Unexpected);
		}

		return response.ToStep(step, response.Failure());
	}
}
