using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Seeder.Seeding;

/// <summary>Reads a payload file as the text Postgres stores as jsonb, refusing what jsonb cannot hold.</summary>
internal static partial class JsonPayload
{
	private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

	/// <summary>Reads and validates a JSON file.</summary>
	/// <param name="path">The file.</param>
	/// <param name="display">The path to show in an error.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The file's text, unchanged.</returns>
	/// <exception cref="ArchiveInvalidException">When the file is not UTF-8 JSON, or holds a <c>\u0000</c> escape that jsonb rejects.</exception>
	public static async Task<string> ReadAsync(string path, string display, CancellationToken cancellationToken)
	{
		var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
		string text;
		try
		{
			text = Strict.GetString(bytes);
			using var document = JsonDocument.Parse(text);
		}
		catch (Exception ex) when (ex is JsonException or DecoderFallbackException)
		{
			throw new ArchiveInvalidException($"{display} is not valid UTF-8 JSON.", ex);
		}

		if (NulEscape().IsMatch(text))
		{
			throw new ArchiveInvalidException($"{display} holds a \\u0000 escape, which jsonb cannot store.");
		}

		return text;
	}

	[GeneratedRegex(@"(?<!\\)(\\\\)*\\u0000")]
	private static partial Regex NulEscape();
}
