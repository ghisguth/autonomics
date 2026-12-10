using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>
/// Projects every stored FitIndex upload into <c>body_measurements</c> rows (ANALYTICS.md §2). Pure and versioned: the same uploads always give
/// the same rows, and a change of any rule here raises <see cref="Version"/>.
/// </summary>
public static class BodyMeasurementProjector
{
	/// <summary>The projector version stored in <c>body_measurements.projector_version</c>.</summary>
	public const int Version = 2;

	/// <summary>
	/// Projects the uploads. Per kind, the highest-ranked upload (the later last reading, then the greater sha256; never <c>uploaded_at</c> or the id, which
	/// depend on insertion order) whose time span covers a reading decides it: the reading is
	/// projected with that upload's values when the upload holds it and dropped when it does not; readings outside that span come from older uploads.
	/// Within a file, rows equal in every cell collapse and different readings of one second get <see cref="BodyMeasurementRow.Seq"/> in file order.
	/// </summary>
	/// <param name="uploads">Every stored upload, in any order.</param>
	/// <returns>The rows sorted by kind, local time and seq.</returns>
	public static IReadOnlyList<BodyMeasurementRow> Project(IEnumerable<FitIndexUploadInput> uploads)
	{
		ArgumentNullException.ThrowIfNull(uploads);
		var rows = new List<BodyMeasurementRow>();
		var all = uploads.ToList();
		foreach (var kind in Enum.GetValues<FitIndexKind>())
		{
			var covered = new FitIndexSpanSet();
			var ranked = FitIndexSpanPlanner.Rank(all.Where(u => u.Kind == kind).Select(u => new FitIndexUploadSpan(u.Id, kind, u.Sha256, FitIndexSpan.Of(u.Readings))));
			var byId = all.Where(u => u.Kind == kind).ToDictionary(u => u.Id);
			foreach (var rank in ranked)
			{
				var upload = byId[rank.Id];
				var readings = Collapse(upload.Readings);
				var seqs = new Dictionary<DateTime, int>();
				foreach (var reading in readings)
				{
					var seq = seqs.GetValueOrDefault(reading.MeasuredLocal);
					seqs[reading.MeasuredLocal] = seq + 1;
					if (!covered.Contains(reading.MeasuredLocal))
					{
						rows.Add(new BodyMeasurementRow(reading)
						{
							Seq = seq,
							Date = DateOnly.FromDateTime(reading.MeasuredLocal),
							UploadId = upload.Id,
							ProjectorVersion = Version,
						});
					}
				}

				covered.Add(rank.Span!.Value);
			}
		}

		return [.. rows.OrderBy(r => r.Kind).ThenBy(r => r.MeasuredLocal).ThenBy(r => r.Seq)];
	}

	/// <summary>Drops the rows of a file that repeat an earlier row in every cell, keeping file order.</summary>
	/// <param name="readings">The rows of one file.</param>
	/// <returns>The distinct rows.</returns>
	public static IReadOnlyList<FitIndexReading> Collapse(IEnumerable<FitIndexReading> readings)
	{
		ArgumentNullException.ThrowIfNull(readings);
		return [.. readings.Distinct()];
	}
}
