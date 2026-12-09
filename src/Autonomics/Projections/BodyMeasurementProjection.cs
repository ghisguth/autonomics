using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Projections;
using Autonomics.Models;
using Autonomics.Storage;
using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Projections;

/// <summary>Rebuilds <c>body_measurements</c> from every stored <c>fitindex_uploads</c> row with <see cref="BodyMeasurementProjector"/>.</summary>
public sealed class BodyMeasurementProjection : IProjection
{
	private readonly IDbContextFactory<AutonomicsDbContext> _contextFactory;
	private readonly TimeProvider _timeProvider;

	/// <summary>Initializes a new instance of the <see cref="BodyMeasurementProjection"/> class.</summary>
	/// <param name="contextFactory">Creates contexts over the shared data source.</param>
	/// <param name="timeProvider">The clock that stamps <c>projected_at</c>.</param>
	public BodyMeasurementProjection(IDbContextFactory<AutonomicsDbContext> contextFactory, TimeProvider timeProvider)
	{
		_contextFactory = contextFactory;
		_timeProvider = timeProvider;
	}

	/// <inheritdoc />
	public ReprocessScope Scope => ReprocessScope.Body;

	/// <inheritdoc />
	public async Task<int> ReprocessAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken cancellationToken)
	{
		await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		// The merge needs every upload, so the lock comes first: two concurrent runs (an upload each) would otherwise each project without the other's file.
		await context.Database.ExecuteSqlRawAsync("LOCK TABLE body_measurements IN SHARE ROW EXCLUSIVE MODE", cancellationToken).ConfigureAwait(false);

		var projectedAt = _timeProvider.GetUtcNow();
		var uploads = await ReadUploadsAsync(context, cancellationToken).ConfigureAwait(false);
		var rows = BodyMeasurementProjector.Project(uploads)
			.Where(r => (fromDate is null || r.Date >= fromDate) && (toDate is null || r.Date <= toDate))
			.Select(r => ToEntity(r, projectedAt))
			.ToList();

		var existing = context.BodyMeasurements.Where(e => (fromDate == null || e.Date >= fromDate) && (toDate == null || e.Date <= toDate));
		await existing.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
		context.BodyMeasurements.AddRange(rows);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		return rows.Count;
	}

	/// <summary>Copies a projected row into its entity.</summary>
	/// <param name="row">The row.</param>
	/// <param name="projectedAt">When the run projected it.</param>
	/// <returns>The entity.</returns>
	internal static BodyMeasurementEntity ToEntity(BodyMeasurementRow row, DateTimeOffset projectedAt) => new()
	{
		Kind = WireValues.ToText(row.Kind),
		MeasuredLocal = row.MeasuredLocal,
		Seq = row.Seq,
		Date = row.Date,
		UploadId = row.UploadId,
		WeightKg = row.WeightKg,
		Bmi = row.Bmi,
		BodyFatPercent = row.BodyFatPercent,
		FatFreeKg = row.FatFreeKg,
		SubcutaneousFatPercent = row.SubcutaneousFatPercent,
		VisceralFat = row.VisceralFat,
		BodyWaterPercent = row.BodyWaterPercent,
		SkeletalMusclePercent = row.SkeletalMusclePercent,
		MuscleMassKg = row.MuscleMassKg,
		BoneMassKg = row.BoneMassKg,
		ProteinPercent = row.ProteinPercent,
		BmrKcal = row.BmrKcal,
		MetabolicAge = row.MetabolicAge,
		NeckCm = row.NeckCm,
		ShoulderCm = row.ShoulderCm,
		ChestCm = row.ChestCm,
		WaistCm = row.WaistCm,
		AbdomenCm = row.AbdomenCm,
		HipCm = row.HipCm,
		BicepsLeftCm = row.BicepsLeftCm,
		BicepsRightCm = row.BicepsRightCm,
		ThighLeftCm = row.ThighLeftCm,
		ThighRightCm = row.ThighRightCm,
		CalfLeftCm = row.CalfLeftCm,
		CalfRightCm = row.CalfRightCm,
		WaistHipRatio = row.WaistHipRatio,
		ProjectorVersion = row.ProjectorVersion,
		ProjectedAt = projectedAt,
	};

	// A stored file that no longer parses fails the whole run: skipping it would silently drop its readings.
	private static async Task<List<FitIndexUploadInput>> ReadUploadsAsync(AutonomicsDbContext context, CancellationToken cancellationToken)
	{
		var stored = await context.FitIndexUploads.AsNoTracking()
			.OrderBy(u => u.Id)
			.Select(u => new { u.Id, u.Kind, u.UploadedAt, u.RawCsv })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		var uploads = new List<FitIndexUploadInput>(stored.Count);
		foreach (var upload in stored)
		{
			FitIndexFile file;
			try
			{
				file = FitIndexCsvParser.Parse(upload.RawCsv);
			}
			catch (FitIndexCsvException ex)
			{
				throw new InvalidOperationException($"Stored FitIndex upload {upload.Id} cannot be parsed: {ex.Message}", ex);
			}

			if (file.Kind != WireValues.ParseFitIndexKind(upload.Kind))
			{
				throw new InvalidOperationException($"Stored FitIndex upload {upload.Id} is stored as a different kind than its header says.");
			}

			uploads.Add(new FitIndexUploadInput(upload.Id, upload.UploadedAt, file.Kind, file.Readings));
		}

		return uploads;
	}
}
