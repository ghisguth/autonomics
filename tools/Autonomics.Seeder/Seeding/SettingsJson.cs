using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Autonomics.Seeder.Seeding;

/// <summary>Reads a settings file: a JSON object with exactly the keys of its table row (docs/infra/DATA.md).</summary>
internal static class SettingsJson
{
	/// <summary>Reads and validates the shape of a settings file.</summary>
	/// <param name="path">The file.</param>
	/// <param name="display">The path to show in an error.</param>
	/// <param name="keys">The keys the object must have, no more and no fewer.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The parsed document; the caller disposes it.</returns>
	/// <exception cref="ArchiveInvalidException">When the file is not UTF-8 JSON, not an object, or its keys differ from <paramref name="keys"/>.</exception>
	public static async Task<JsonDocument> ReadAsync(string path, string display, IReadOnlyList<string> keys, CancellationToken cancellationToken)
	{
		var text = await JsonPayload.ReadAsync(path, display, cancellationToken).ConfigureAwait(false);
		var document = JsonDocument.Parse(text);
		if (document.RootElement.ValueKind != JsonValueKind.Object)
		{
			document.Dispose();
			throw new ArchiveInvalidException($"{display} is not a JSON object.");
		}

		var names = document.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToList();
		var expected = keys.Order(StringComparer.Ordinal).ToList();
		if (!names.SequenceEqual(expected))
		{
			document.Dispose();
			throw new ArchiveInvalidException($"{display} must hold exactly the keys {string.Join(", ", expected)}.");
		}

		return document;
	}
}
