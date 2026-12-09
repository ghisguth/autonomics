using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Projections;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Projections;

/// <summary>
/// Stores an uploaded FitIndex CSV verbatim and re-projects <c>body_measurements</c>. The file is validated first, so one bad file can never
/// break every later body reprocess, and the uploaded name is never read.
/// </summary>
public sealed class FitIndexUploadService
{
	private const int ShortHashLength = 12;

	private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;
	private readonly ReprocessService _reprocess;

	/// <summary>Initializes a new instance of the <see cref="FitIndexUploadService"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="timeProvider">The clock that stamps <c>uploaded_at</c>.</param>
	/// <param name="reprocess">Runs the body projection after the file is stored.</param>
	public FitIndexUploadService(IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider, ReprocessService reprocess)
	{
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
		_reprocess = reprocess;
	}

	/// <summary>Validates and stores a file (a no-op for bytes stored before), then rebuilds <c>body_measurements</c>.</summary>
	/// <param name="bytes">The file bytes, stored as they are.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored upload and the projection result.</returns>
	/// <exception cref="FitIndexCsvException">The bytes are not strict UTF-8 or not a FitIndex CSV; nothing is stored.</exception>
	public async Task<FitIndexUploadResponse> StoreAsync(byte[] bytes, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(bytes);
		string text;
		try
		{
			text = StrictUtf8.GetString(bytes);
		}
		catch (DecoderFallbackException ex)
		{
			throw new FitIndexCsvException("The file is not valid UTF-8", ex);
		}

		var file = FitIndexCsvParser.Parse(text);
		var sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
		var filename = $"{WireValues.ToText(file.Kind)}-{sha256[..ShortHashLength]}.csv";

		long id;
		bool added;
		await using (var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
		{
			var kind = WireValues.ToText(file.Kind);
			var uploadedAt = _timeProvider.GetUtcNow();
			var inserted = await context.Database.ExecuteSqlAsync(
				$"INSERT INTO fitindex_uploads (kind, filename, raw_csv, sha256, uploaded_at) VALUES ({kind}, {filename}, {text}, {sha256}, {uploadedAt}) ON CONFLICT (sha256) DO NOTHING",
				cancellationToken).ConfigureAwait(false);
			added = inserted == 1;
			id = await context.FitIndexUploads.Where(u => u.Sha256 == sha256).Select(u => u.Id).SingleAsync(cancellationToken).ConfigureAwait(false);
		}

		var projected = await _reprocess.RunAsync(new ReprocessRequest { Scope = ReprocessScope.Body }, cancellationToken).ConfigureAwait(false);
		return new FitIndexUploadResponse
		{
			UploadId = id,
			Kind = file.Kind,
			Filename = filename,
			Sha256 = sha256,
			AlreadyStored = !added,
			Readings = BodyMeasurementProjector.Collapse(file.Readings).Count,
			BodyMeasurementRows = projected.BodyMeasurementRows ?? 0,
		};
	}
}
