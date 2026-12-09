using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// The canonical file format of a JSON payload written back to the archive (docs/architecture/DATA-MODEL.md section 6):
/// the properties in the order Postgres' jsonb prints them, 4-space indent, LF, one trailing newline, UTF-8 without a
/// preamble. Numbers keep the text jsonb printed. Only what JSON requires is escaped, plus surrogate pairs as
/// <c>😀</c> (the relaxed encoder covers the basic plane only); the same input always gives the same bytes.
/// </summary>
internal static class CanonicalJson
{
	private static readonly JsonWriterOptions Options = new()
	{
		Indented = true,
		IndentSize = 4,
		NewLine = "\n",
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
	};

	/// <summary>Writes a JSON text in the canonical format.</summary>
	/// <param name="json">The JSON text, as <c>payload::text</c> returns it.</param>
	/// <returns>The file's bytes.</returns>
	public static byte[] ToBytes(string json)
	{
		using var document = JsonDocument.Parse(json);
		using var stream = new MemoryStream();
		using (var writer = new Utf8JsonWriter(stream, Options))
		{
			document.RootElement.WriteTo(writer);
		}

		stream.WriteByte((byte)'\n');
		return stream.ToArray();
	}
}
