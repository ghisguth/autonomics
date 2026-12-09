using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Projections;

/// <summary>Runs the projection a reprocess request names, or every registered projection in scope order.</summary>
public sealed class ReprocessService
{
	private readonly IReadOnlyList<IProjection> _projections;

	/// <summary>Initializes a new instance of the <see cref="ReprocessService"/> class.</summary>
	/// <param name="projections">Every registered projection.</param>
	public ReprocessService(IEnumerable<IProjection> projections)
	{
		ArgumentNullException.ThrowIfNull(projections);
		_projections = [.. projections.OrderBy(p => p.Scope)];
	}

	/// <summary>Rebuilds the requested projections over the requested range.</summary>
	/// <param name="request">The request; the caller has validated it.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The range and the rows written per projection.</returns>
	public async Task<ReprocessResponse> RunAsync(ReprocessRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		int? dailyWellnessRows = null;
		int? bodyMeasurementRows = null;
		int? activityRows = null;
		foreach (var projection in _projections.Where(p => request.Scope is null || request.Scope == p.Scope))
		{
			var written = await projection.ReprocessAsync(request.From, request.To, cancellationToken).ConfigureAwait(false);
			if (projection.Scope == ReprocessScope.Daily)
			{
				dailyWellnessRows = written;
			}
			else if (projection.Scope == ReprocessScope.Body)
			{
				bodyMeasurementRows = written;
			}
			else if (projection.Scope == ReprocessScope.Activities)
			{
				activityRows = written;
			}
		}

		return new ReprocessResponse { From = request.From, To = request.To, DailyWellnessRows = dailyWellnessRows, BodyMeasurementRows = bodyMeasurementRows, ActivityRows = activityRows };
	}
}
