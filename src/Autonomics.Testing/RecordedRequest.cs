namespace Autonomics.Testing;

public sealed record RecordedRequest(string Method, Uri Uri, string Url, string Body, string? ContentType, Dictionary<string, string> Headers);
