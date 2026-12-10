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
	/// <inheritdoc />
	public ReprocessScope Scope => ReprocessScope.Body;

	/// <inheritdoc />
	public async Task<int> ReprocessAsync(AutonomicsDbContext context, DateOnly? fromDate, DateOnly? toDate, DateTimeOffset projectedAt, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(context);

		// The merge needs every upload; ReprocessService took the table lock first, so a concurrent run (an upload each) cannot project without the other's file.
		var uploads = await ReadUploadsAsync(context, cancellationToken).ConfigureAwait(false);
		var rows = BodyMeasurementProjector.Project(uploads)
			.Where(r => (fromDate is null || r.Date >= fromDate) && (toDate is null || r.Date <= toDate))
			.Select(r => ToEntity(r, projectedAt))
			.ToList();

		var existing = context.BodyMeasurements.Where(e => (fromDate == null || e.Date >= fromDate) && (toDate == null || e.Date <= toDate));
		await existing.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
		context.BodyMeasurements.AddRange(rows);
		await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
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
				throw new ProjectionIntegrityException($"Stored FitIndex upload {upload.Id} cannot be parsed.", ex);
			}

			if (file.Kind != WireValues.ParseFitIndexKind(upload.Kind))
			{
				throw new ProjectionIntegrityException($"Stored FitIndex upload {upload.Id} is stored as a different kind than its header says.");
			}

			uploads.Add(new FitIndexUploadInput(upload.Id, upload.UploadedAt, file.Kind, file.Readings));
		}

		return uploads;
	}
}
