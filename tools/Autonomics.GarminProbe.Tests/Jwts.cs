using System.Text;

namespace Autonomics.GarminProbe.Tests;

internal static class Jwts
{
	public static string Make(string clientId, long issuedAt, long expires)
	{
		static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
		return $"{B64("{\"alg\":\"none\"}")}.{B64($"{{\"client_id\":\"{clientId}\",\"exp\":{expires},\"iat\":{issuedAt},\"sub\":\"SUBJECT-SENTINEL\"}}")}.signature";
	}
}
