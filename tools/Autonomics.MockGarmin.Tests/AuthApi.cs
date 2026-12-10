using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;

using Xunit;

namespace Autonomics.MockGarmin.Tests;

/// <summary>The raw requests of the login protocol, as the probe and the future C# auth client send them.</summary>
internal static class AuthApi
{
	public const string ClientId = "GARMIN_CONNECT_MOBILE_ANDROID_DI_2025Q2";
	public const string OldClientId = "GARMIN_CONNECT_MOBILE_ANDROID_DI_2024Q4";
	public const string Service = "https://mobile.integration.garmin.com/gcm/ios";
	public const string GrantType = "https://connectapi.garmin.com/di-oauth2-service/oauth/grant/service_ticket";
	public const string Username = "dev@example.com";
	public const string Password = "mock-password";
	public const string SocialProfile = "/userprofile-service/socialProfile";
	public const string LoginUrl = "/mobile/api/login?clientId=GCM_IOS_DARK&locale=en-US&service=https%3A%2F%2Fmobile.integration.garmin.com%2Fgcm%2Fios";
	public const string VerifyUrl = "/mobile/api/mfa/verifyCode?clientId=GCM_IOS_DARK&locale=en-US&service=https%3A%2F%2Fmobile.integration.garmin.com%2Fgcm%2Fios";
	public const string TokenUrl = "/di-oauth2-service/oauth/token";

	public static HttpClient CreateSsoClient(this MockGarminFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);
		return factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
	}

	public static Task<Reply> LoginAsync(this HttpClient client, string username = Username, string password = Password, string url = LoginUrl) =>
		client.PostJsonAsync(url, new { username, password, rememberMe = true, captchaToken = string.Empty });

	public static Task<Reply> VerifyAsync(this HttpClient client, string code, string method = "email") =>
		client.PostJsonAsync(VerifyUrl, new { mfaMethod = method, mfaVerificationCode = code, rememberMyBrowser = true, reconsentList = Array.Empty<string>(), mfaSetup = false });

	public static Task<Reply> ExchangeAsync(this HttpClient client, string ticket, string clientId = ClientId, string service = Service, string grant = GrantType, string? basicId = null) =>
		client.PostFormAsync(basicId ?? clientId, new() { ["client_id"] = clientId, ["service_ticket"] = ticket, ["grant_type"] = grant, ["service_url"] = service });

	public static Task<Reply> RefreshAsync(this HttpClient client, string refreshToken, string clientId = ClientId) =>
		client.PostFormAsync(clientId, new() { ["grant_type"] = "refresh_token", ["client_id"] = clientId, ["refresh_token"] = refreshToken });

	/// <summary>Logs in without MFA and exchanges the ticket.</summary>
	/// <returns>The exchange reply, which must be a success.</returns>
	public static async Task<Reply> LoginAndExchangeAsync(this HttpClient client, string clientId = ClientId)
	{
		var login = await client.LoginAsync().ConfigureAwait(false);
		var exchange = await client.ExchangeAsync(login.String("serviceTicketId")!, clientId).ConfigureAwait(false);
		return exchange.Status == HttpStatusCode.OK ? exchange : throw new InvalidOperationException("The exchange failed: " + exchange.Status);
	}

	public static Task<Reply> PutAuthAsync(this HttpClient client, object patch) => client.SendJsonAsync(HttpMethod.Put, "/mock/auth", patch);

	public static Task<Reply> PostJsonAsync(this HttpClient client, string url, object body) => client.SendJsonAsync(HttpMethod.Post, url, body);

	public static async Task<Reply> PostFormAsync(this HttpClient client, string? basicId, Dictionary<string, string> form)
	{
		ArgumentNullException.ThrowIfNull(client);
		using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(TokenUrl, UriKind.Relative)) { Content = new FormUrlEncodedContent(form) };
		if (basicId is not null)
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(basicId + ":")));
		}

		return await ReadAsync(client, request).ConfigureAwait(false);
	}

	public static async Task<HttpStatusCode> GetStatusAsync(this HttpClient client, string url, string? bearer = null)
	{
		ArgumentNullException.ThrowIfNull(client);
		using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(url, UriKind.Relative));
		if (bearer is not null)
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
		}

		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
		return response.StatusCode;
	}

	public static async Task<Reply> SendJsonAsync(this HttpClient client, HttpMethod method, string url, object body)
	{
		ArgumentNullException.ThrowIfNull(client);
		using var request = new HttpRequestMessage(method, new Uri(url, UriKind.Relative)) { Content = JsonContent.Create(body) };
		return await ReadAsync(client, request).ConfigureAwait(false);
	}

	public static async Task<Reply> ReadAsync(HttpClient client, HttpRequestMessage request)
	{
		using var response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
		var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
		JsonElement json = default;
		try
		{
			using var document = JsonDocument.Parse(text);
			json = document.RootElement.Clone();
		}
		catch (JsonException)
		{
			// Not JSON (an HTML block page or an empty body): Json stays undefined.
		}

		return new Reply(response.StatusCode, response.Headers, text, json);
	}

	/// <summary>Decodes the payload claims of a JWT.</summary>
	/// <returns>The claims object.</returns>
	public static JsonElement Claims(string jwt) => Parse(jwt.Split('.')[1]);

	public static JsonElement Header(string jwt) => Parse(jwt.Split('.')[0]);

	private static JsonElement Parse(string part)
	{
		using var document = JsonDocument.Parse(Decode(part));
		return document.RootElement.Clone();
	}

	private static byte[] Decode(string part)
	{
		var text = part.Replace('-', '+').Replace('_', '/');
		return Convert.FromBase64String(text.PadRight(text.Length + ((4 - (text.Length % 4)) % 4), '='));
	}
}
