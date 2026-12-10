using System.Text.Json;

namespace Autonomics.GarminProbe.Protocol;

/// <summary>One Connect API call (GET socialProfile) that proves a token works. It reports the status and whether the body is a JSON object, nothing else.</summary>
public sealed class ConnectCheck
{
	private readonly HttpClient _client;
	private readonly TimeProvider _time;

	public ConnectCheck(HttpClient client, TimeProvider time)
	{
		_client = client;
		_time = time;
	}

	public async Task<StepResult> GetSocialProfileAsync(TokenSet tokens, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(tokens);
		const string step = "api-get";
		using var request = ProbeResponse.CreateRequest(HttpMethod.Get, GarminEndpoints.SocialProfileUri);
		foreach (var (name, value) in GarminEndpoints.NativeHeaders())
		{
			request.Headers.TryAddWithoutValidation(name, value);
		}

		request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + tokens.AccessToken);
		request.Headers.TryAddWithoutValidation("Accept", "application/json");

		using var response = await ProbeResponse.SendAsync(_client, request, _time, cancellationToken).ConfigureAwait(false);
		if (response.IsSuccess)
		{
			return response.ToStep(step, response.Json is { ValueKind: JsonValueKind.Object } ? StepOutcome.Success : StepOutcome.Unexpected);
		}

		return response.ToStep(step, response.Failure());
	}
}
