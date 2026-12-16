using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Autonomics.Testing;

/// <summary>An in-process stand-in for Garmin: serves queued synthetic responses per URL (without the query) and throws on anything else, so no test can reach the network.</summary>
public sealed class StubHandler : HttpMessageHandler
{
	private readonly Dictionary<string, Queue<Func<HttpResponseMessage>>> _routes = [];

	private readonly List<RecordedRequest> _requests = [];

	public IReadOnlyList<RecordedRequest> Requests => _requests;

	/// <summary>How many times this handler was disposed (a session that was parked must be disposed exactly once).</summary>
	public int DisposeCount { get; private set; }

	public StubHandler Enqueue(string endpoint, int status, string body, string? contentType = "application/json", params (string Name, string Value)[] headers)
	{
		if (!_routes.TryGetValue(endpoint, out var queue))
		{
			queue = new Queue<Func<HttpResponseMessage>>();
			_routes[endpoint] = queue;
		}

		queue.Enqueue(() =>
		{
			var response = new HttpResponseMessage((HttpStatusCode)status)
			{
				Content = ContentOf(body, contentType),
			};
			foreach (var (name, value) in headers)
			{
				response.Headers.TryAddWithoutValidation(name, value);
			}

			return response;
		});
		return this;
	}

	/// <summary>Queues a transport failure (as a dropped connection or a timeout would raise).</summary>
	/// <param name="endpoint">The URL without its query.</param>
	/// <returns>This stub.</returns>
	public StubHandler EnqueueTransportFailure(string endpoint)
	{
		if (!_routes.TryGetValue(endpoint, out var queue))
		{
			queue = new Queue<Func<HttpResponseMessage>>();
			_routes[endpoint] = queue;
		}

		queue.Enqueue(() => throw new HttpRequestException("connection dropped"));
		return this;
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			DisposeCount++;
		}

		base.Dispose(disposing);
	}

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		var uri = request.RequestUri!;
		var key = uri.GetLeftPart(UriPartial.Path);
		var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
		_requests.Add(new RecordedRequest(request.Method.Method, uri, key, body, request.Content?.Headers.ContentType?.ToString(), request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase)));

		if (!_routes.TryGetValue(key, out var queue) || queue.Count == 0)
		{
			throw new InvalidOperationException($"The stub has no response for {request.Method} {key}.");
		}

		return queue.Dequeue()();
	}

	// A null content type sends no Content-Type header: StringContent would default a null media type to text/plain, which is not what a row claiming none means.
	private static StringContent ContentOf(string body, string? contentType)
	{
		var content = new StringContent(body, Encoding.UTF8);
		content.Headers.ContentType = contentType is null ? null : MediaTypeHeaderValue.Parse(contentType);
		return content;
	}
}
