namespace Autonomics.Testing;

public sealed record RecordedRequest(string Method, Uri Uri, string Endpoint, string Body, string? ContentType, Dictionary<string, string> Headers);
