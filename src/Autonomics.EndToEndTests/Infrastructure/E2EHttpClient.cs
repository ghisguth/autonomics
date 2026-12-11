using System.Diagnostics.CodeAnalysis;

namespace Autonomics.EndToEndTests.Infrastructure;

internal static class E2EHttpClient
{
	[SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "HttpClient takes ownership of HttpClientHandler and disposes it.")]
	[SuppressMessage("Security", "CA5400:Ensure HttpClient creation enables CheckCertificateRevocationList", Justification = "Test-only client; in-cluster dev traffic uses self-signed certificates without revocation lists.")]
	public static HttpClient Create()
	{
		var handler = new HttpClientHandler
		{
			// Accept the dev/self-signed cert used by the in-cluster service.
			// TEST_INSECURE_TLS must be set (or TEST_SERVER_URL uses http) to activate;
			// production runs use http inside the cluster so this callback is not reached.
			ServerCertificateCustomValidationCallback =
				string.Equals(
					Environment.GetEnvironmentVariable("TEST_INSECURE_TLS"),
					"true",
					StringComparison.OrdinalIgnoreCase)
					? (_, _, _, _) => true
					: null,
		};

		return new HttpClient(handler, disposeHandler: true)
		{
			BaseAddress = TestEndpoint.BaseAddress,
		};
	}

	/// <summary>Sends an HTTP request with retry logic for transient or warm-up errors.</summary>
	public static async Task<HttpResponseMessage> SendWithRetryAsync(
		this HttpClient client,
		Func<HttpRequestMessage> requestFactory,
		CancellationToken cancellationToken,
		int maxAttempts = 5,
		int delayMs = 2000)
	{
		for (var attempt = 1; attempt <= maxAttempts; attempt++)
		{
			// The request is owned here and disposed every iteration. The response on the success
			// path is handed to the caller and must NOT be disposed here (a `finally` would dispose
			// the body the caller still needs to read).
			using var request = requestFactory();

			try
			{
				var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

				if (response.StatusCode != HttpStatusCode.ServiceUnavailable)
				{
					return response; // caller owns and disposes it
				}

				// Transient 503 (warm-up) — dispose this response and retry.
				Console.WriteLine($"[e2e] Attempt {attempt} returned 503 Service Unavailable, retrying...");
				response.Dispose();
			}
			catch (HttpRequestException ex) when (attempt < maxAttempts)
			{
				Console.WriteLine($"[e2e] Attempt {attempt} failed with exception: {ex.Message}");
			}

			if (attempt < maxAttempts)
			{
				await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
			}
		}

		throw new HttpRequestException("Exceeded maximum retry attempts.");
	}

	public static Task<HttpResponseMessage> GetWithRetryAsync(
		this HttpClient client,
		string requestUri,
		CancellationToken cancellationToken,
		int maxAttempts = 5,
		int delayMs = 2000)
	{
		return client.SendWithRetryAsync(
			() => new HttpRequestMessage(HttpMethod.Get, requestUri),
			cancellationToken,
			maxAttempts,
			delayMs);
	}

	/// <summary>PUTs a JSON body (idempotent, so safe to retry on a transient 503).</summary>
	public static Task<HttpResponseMessage> PutJsonWithRetryAsync(
		this HttpClient client,
		string requestUri,
		JsonNode body,
		CancellationToken cancellationToken)
	{
		return client.SendWithRetryAsync(
			() => new HttpRequestMessage(HttpMethod.Put, requestUri) { Content = JsonContent.Create(body) },
			cancellationToken);
	}
}
