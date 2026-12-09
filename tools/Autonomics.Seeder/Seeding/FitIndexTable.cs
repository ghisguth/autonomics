using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Seeder.Seeding;

/// <summary>
/// <c>fitindex_uploads</c>: one row per distinct file (by sha256 of its bytes), insert-only. The stored name is
/// neutral (<c>&lt;kind&gt;-&lt;12 hex&gt;.csv</c>); the file's own name carries a real name and is never read into the
/// database, a message or a log. The CSV text keeps its UTF-8 BOM.
/// </summary>
internal sealed class FitIndexTable : ISeedTable
{
	private const string Stage = "stage_fitindex_uploads";

	private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

	/// <inheritdoc />
	public string Name => "fitindex_uploads";

	/// <inheritdoc />
	public string CountSql => $"SELECT count(*) FROM {Name}";

	/// <inheritdoc />
	public string StagingSql => $"CREATE TEMP TABLE {Stage} (kind text, filename text, raw_csv text, sha256 text) ON COMMIT DROP";

	/// <inheritdoc />
	public string ClassifySql => SeedSql.Classify(Name, Stage, ["sha256"], []);

	/// <inheritdoc />
	public string MergeSql =>
		$"INSERT INTO {Name} (kind, filename, raw_csv, sha256, uploaded_at) SELECT kind, filename, raw_csv, sha256, @now FROM {Stage} ON CONFLICT (sha256) DO NOTHING";

	/// <summary>Builds the stored file name.</summary>
	/// <param name="kind">The FitIndex kind.</param>
	/// <param name="sha256">The lower-case hex sha256 of the file's bytes.</param>
	/// <returns><c>&lt;kind&gt;-&lt;first 12 hex&gt;.csv</c>.</returns>
	public static string NeutralFileName(string kind, string sha256) => $"{kind}-{sha256[..12]}.csv";

	/// <inheritdoc />
	public int Total(ArchiveListing listing) => listing.FitIndex.Count;

	/// <inheritdoc />
	public async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		var seen = new HashSet<string>(StringComparer.Ordinal);
		await using var writer = await connection.BeginBinaryImportAsync($"COPY {Stage} (kind, filename, raw_csv, sha256) FROM STDIN (FORMAT BINARY)", cancellationToken).ConfigureAwait(false);
		foreach (var file in listing.FitIndex)
		{
			var bytes = await File.ReadAllBytesAsync(file.Path, cancellationToken).ConfigureAwait(false);
			var sha = Sha256Hex.Of(bytes);
			progress.Advance();
			if (!seen.Add(sha))
			{
				continue;
			}

			string text;
			try
			{
				text = Strict.GetString(bytes);
			}
			catch (DecoderFallbackException ex)
			{
				throw new ArchiveInvalidException($"{layout.Display(file.Path)} is not valid UTF-8.", ex);
			}

			await writer.StartRowAsync(cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(file.Kind, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(NeutralFileName(file.Kind, sha), NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(text, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(sha, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
		}

		await writer.CompleteAsync(cancellationToken).ConfigureAwait(false);
	}
}
