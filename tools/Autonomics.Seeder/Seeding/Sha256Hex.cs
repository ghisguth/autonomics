using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Seeder.Seeding;

/// <summary>Lower-case hex sha256, the form every <c>sha256</c> column and the FIT blob key use.</summary>
public static class Sha256Hex
{
	/// <summary>Hashes bytes.</summary>
	/// <param name="bytes">The bytes.</param>
	/// <returns>64 lower-case hex characters.</returns>
	public static string Of(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

	/// <summary>Hashes a file without loading it whole.</summary>
	/// <param name="path">The file.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>64 lower-case hex characters.</returns>
	public static async Task<string> OfFileAsync(string path, CancellationToken cancellationToken)
	{
		await using var stream = File.OpenRead(path);
		return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
	}
}
