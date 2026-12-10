using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Autonomics.MockGarmin;

/// <summary>The unsigned JWT the DI exchange issues as the access token: the claims the probe reads (<c>client_id</c>, <c>iat</c>, <c>exp</c>) plus a <c>jti</c>.</summary>
internal static class MockJwt
{
	private const string Header = """{"alg":"none","typ":"JWT"}""";

	public static string Create(string clientId, DateTimeOffset issuedAt, int lifetimeSeconds)
	{
		var iat = issuedAt.ToUnixTimeSeconds();
		var claims = new JsonObject
		{
			["client_id"] = clientId,
			["iat"] = iat,
			["exp"] = iat + lifetimeSeconds,
			["jti"] = Guid.NewGuid().ToString(),
		};
		return string.Join('.', Encode(Header), Encode(claims.ToJsonString()), Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16)));
	}

	private static string Encode(string json) => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));
}
