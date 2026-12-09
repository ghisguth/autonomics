using System.Threading;
using System.Threading.Tasks;

using Autonomics.Console;
using Autonomics.Seeder.Data;

using Npgsql;

using NpgsqlTypes;

namespace Autonomics.Seeder.Seeding;

/// <summary><c>garmin_profile_raw</c>: one row per profile kind, the payload verbatim.</summary>
internal sealed class ProfilePayloadTable : RawTable
{
	/// <summary>Initializes a new instance of the <see cref="ProfilePayloadTable"/> class.</summary>
	public ProfilePayloadTable()
		: base("garmin_profile_raw", "kind text, payload jsonb", ["kind"], ["payload"], ["payload"])
	{
	}

	/// <inheritdoc />
	public override int Total(ArchiveListing listing) => listing.Profiles.Count;

	/// <inheritdoc />
	public override async Task StageAsync(NpgsqlConnection connection, ArchiveLayout layout, ArchiveListing listing, ProgressScope progress, CancellationToken cancellationToken)
	{
		await using var writer = await connection.BeginBinaryImportAsync($"COPY {Stage} (kind, payload) FROM STDIN (FORMAT BINARY)", cancellationToken).ConfigureAwait(false);
		foreach (var file in listing.Profiles)
		{
			var payload = await JsonPayload.ReadAsync(file.Path, layout.Display(file.Path), cancellationToken).ConfigureAwait(false);
			await writer.StartRowAsync(cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(file.Kind, NpgsqlDbType.Text, cancellationToken).ConfigureAwait(false);
			await writer.WriteAsync(payload, NpgsqlDbType.Jsonb, cancellationToken).ConfigureAwait(false);
			progress.Advance();
		}

		await writer.CompleteAsync(cancellationToken).ConfigureAwait(false);
	}
}
