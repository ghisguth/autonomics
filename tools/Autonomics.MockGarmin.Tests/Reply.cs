using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Autonomics.MockGarmin.Tests;

/// <summary>One mock answer: the status, the headers and the JSON body (an empty object when the body is not JSON).</summary>
internal sealed record Reply(HttpStatusCode Status, HttpResponseHeaders Headers, string Text, JsonElement Json)
{
	public IReadOnlyList<string> Keys => Json.ValueKind == JsonValueKind.Object ? [.. Json.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)] : [];

	public string? String(params string[] path)
	{
		var node = Json;
		foreach (var name in path)
		{
			if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(name, out node))
			{
				return null;
			}
		}

		return node.ValueKind == JsonValueKind.String ? node.GetString() : node.ToString();
	}
}
