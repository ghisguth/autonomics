using System;
using System.Collections.Generic;
using System.Linq;

using Autonomics.Models;

namespace Autonomics.Analytics.Projections;

/// <summary>Decides which stored files <see cref="BodyMeasurementProjector"/> has to read, from their spans alone.</summary>
public static class FitIndexSpanPlanner
{
	/// <summary>
	/// Gives the rank of an upload within its kind: the later last reading first, then the greater sha256 (ordinal).
	/// </summary>
	/// <param name="uploads">The uploads of one kind.</param>
	/// <returns>The uploads with a span, highest rank first.</returns>
	public static IEnumerable<FitIndexUploadSpan> Rank(IEnumerable<FitIndexUploadSpan> uploads)
	{
		ArgumentNullException.ThrowIfNull(uploads);
		return uploads.Where(u => u.Span is not null)
			.OrderByDescending(u => u.Span!.Value.Last)
			.ThenByDescending(u => u.Sha256, StringComparer.Ordinal);
	}

	/// <summary>
	/// Gives the ids of the uploads whose readings can still reach the projection: per kind, every upload whose span is not inside one merged
	/// interval of the higher-ranked spans. An upload with no span holds no reading and is not listed.
	/// </summary>
	/// <param name="uploads">Every stored upload.</param>
	/// <returns>The ids to read, in ascending order.</returns>
	public static IReadOnlyList<long> NeededIds(IEnumerable<FitIndexUploadSpan> uploads)
	{
		ArgumentNullException.ThrowIfNull(uploads);
		var all = uploads.ToList();
		var needed = new List<long>();
		foreach (var kind in Enum.GetValues<FitIndexKind>())
		{
			var covered = new FitIndexSpanSet();
			foreach (var upload in Rank(all.Where(u => u.Kind == kind)))
			{
				var span = upload.Span!.Value;
				if (!covered.Covers(span))
				{
					needed.Add(upload.Id);
				}

				covered.Add(span);
			}
		}

		needed.Sort();
		return needed;
	}
}
