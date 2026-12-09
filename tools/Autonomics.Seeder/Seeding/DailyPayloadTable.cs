using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Seeder.Seeding;

/// <summary><c>garmin_daily_raw</c>: one row per day and endpoint, the payload verbatim.</summary>
internal sealed class DailyPayloadTable : RawTable
{
	/// <summary>Initializes a new instance of the <see cref="DailyPayloadTable"/> class.</summary>
	public DailyPayloadTable()
		: base("garmin_daily_raw", "date date, endpoint text, payload jsonb", ["date", "endpoint"], ["payload"], ["payload"])
	{
	}

	/// <inheritdoc />
	public override int Total(ArchiveListing listing) => listing.Daily.Count;

	/// <inheritdoc />
	public override async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		await using var writer = await connection.BeginBinaryImportAsync($"COPY {Stage} (date, endpoint, payload) FROM STDIN (FORMAT BINARY)", cancellationToken).ConfigureAwait(false);
		foreach (var file in listing.Daily)
		{
			var payload = await JsonPayload.ReadAsync(file.Path, layout.Display(file.Path), cancellationToken).ConfigureAwait(false);
			await writer.StartRowAsync(cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(file.Date, NpgsqlDbType.Date, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(file.Endpoint, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(payload, NpgsqlDbType.Jsonb, cancellationToken).ConfigureAwait(false);
			progress.Advance();
		}

		await writer.CompleteAsync(cancellationToken).ConfigureAwait(false);
	}
}
