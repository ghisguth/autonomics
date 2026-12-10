using System;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Storage;

namespace Autonomics.Projections;

/// <summary>One derived table rebuilt from the raw layer by <c>POST /api/reprocess</c> (DATA-MODEL.md §1, rule 2).</summary>
public interface IProjection
{
	/// <summary>Gets the scope that selects this projection.</summary>
	ReprocessScope Scope { get; }

	/// <summary>
	/// Replaces the projected rows of a date range with ones rebuilt from the raw rows; a bound that is <see langword="null"/> is open. It runs on the
	/// transaction <see cref="ReprocessService"/> opened and locked, which the service commits: it never begins or commits one itself.
	/// </summary>
	/// <param name="context">The context whose transaction holds the table locks.</param>
	/// <param name="fromDate">The first local day, or <see langword="null"/> for the earliest.</param>
	/// <param name="toDate">The last local day, or <see langword="null"/> for the latest.</param>
	/// <param name="projectedAt">The one instant every row of the run carries.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The number of rows written.</returns>
	/// <exception cref="ProjectionIntegrityException">A stored upload or FIT file cannot be used.</exception>
	Task<int> ReprocessAsync(AutonomicsDbContext context, DateOnly? fromDate, DateOnly? toDate, DateTimeOffset projectedAt, CancellationToken cancellationToken);
}
