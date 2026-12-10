using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Garmin.Auth;

/// <summary>The iOS mobile login of client.py (_do_mobile_login) and its MFA verify. One <see cref="HttpClient"/> serves both calls, so the SSO cookies of the login reach the verify.</summary>
public sealed class MobileSsoLogin
{
	private readonly HttpClient _client;
	private readonly TimeProvider _time;
	private readonly GarminEndpoints _endpoints;

	public MobileSsoLogin(HttpClient client, GarminEndpoints endpoints, TimeProvider time)
	{
		_client = client;
		_time = time;
		_endpoints = endpoints;
	}

	public Task<MobileLoginReply> LoginAsync(string email, string password, CancellationToken cancellationToken)
	{
		var body = new JsonObject
		{
			["username"] = email,
			["password"] = password,
			["rememberMe"] = true,
			["captchaToken"] = string.Empty,
		};
		return PostAsync("sso-login", _endpoints.LoginUri, body, cancellationToken);
	}

	public Task<MobileLoginReply> VerifyMfaAsync(string method, string code, CancellationToken cancellationToken)
	{
		var body = new JsonObject
		{
			["mfaMethod"] = method,
			["mfaVerificationCode"] = code,
			["rememberMyBrowser"] = true,
			["reconsentList"] = new JsonArray(),
			["mfaSetup"] = false,
		};
		return PostAsync("mfa-verify", _endpoints.MfaVerifyUri, body, cancellationToken);
	}

	private async Task<MobileLoginReply> PostAsync(string step, Uri uri, JsonObject body, CancellationToken cancellationToken)
	{
		using var request = GarminResponse.CreateRequest(HttpMethod.Post, uri);
		request.Headers.TryAddWithoutValidation("User-Agent", GarminEndpoints.IosLoginUserAgent);
		request.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*");
		request.Headers.TryAddWithoutValidation("Origin", _endpoints.SsoOrigin);
		request.Content = new StringContent(body.ToJsonString(), null, new MediaTypeHeaderValue("application/json"));

		using var response = await GarminResponse.SendAsync(_client, request, _time, cancellationToken).ConfigureAwait(false);
		if (response.Status == 429)
		{
			return new MobileLoginReply(response.ToStep(step, StepOutcome.RateLimited), null, null);
		}

		if (response.Json is not { ValueKind: JsonValueKind.Object } root)
		{
			// Not a JSON object: an HTML challenge is blocked, anything else is unexpected (a login never "rejects" without a JSON verdict).
			var failure = response.Failure();
			return new MobileLoginReply(response.ToStep(step, failure == StepOutcome.Rejected ? StepOutcome.Unexpected : failure), null, null);
		}

		var type = root.TryGetProperty("responseStatus", out var status) && status.ValueKind == JsonValueKind.Object && status.TryGetProperty("type", out var typeValue) && typeValue.ValueKind == JsonValueKind.String ? typeValue.GetString() : null;
		if (response.CfMitigated is not null)
		{
			return new MobileLoginReply(response.ToStep(step, StepOutcome.Blocked, type), null, null);
		}

		if (type == "SUCCESSFUL" && root.TryGetProperty("serviceTicketId", out var ticket) && ticket.ValueKind == JsonValueKind.String)
		{
			return new MobileLoginReply(response.ToStep(step, StepOutcome.Success, type), ticket.GetString(), null);
		}

		if (type == "MFA_REQUIRED")
		{
			var method = root.TryGetProperty("customerMfaInfo", out var info) && info.ValueKind == JsonValueKind.Object && info.TryGetProperty("mfaLastMethodUsed", out var last) && last.ValueKind == JsonValueKind.String ? last.GetString() : null;
			return new MobileLoginReply(response.ToStep(step, StepOutcome.MfaRequired, type), null, method ?? "email");
		}

		if (type == "INVALID_USERNAME_PASSWORD")
		{
			return new MobileLoginReply(response.ToStep(step, StepOutcome.InvalidCredentials, type), null, null);
		}

		var buried = root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object && error.TryGetProperty("status-code", out var code) && code.ValueKind == JsonValueKind.String && code.GetString() == "429";
		return new MobileLoginReply(response.ToStep(step, buried ? StepOutcome.RateLimited : StepOutcome.Unexpected, type), null, null);
	}
}
