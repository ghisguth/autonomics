using System;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Projections;

/// <summary>One derived table rebuilt from the raw layer by <c>POST /api/reprocess</c> (DATA-MODEL.md §1, rule 2).</summary>
public interface IProjection
{
	/// <summary>Gets the scope that selects this projection.</summary>
	ReprocessScope Scope { get; }

	/// <summary>Replaces the projected rows of a date range with ones rebuilt from the raw rows; a bound that is <see langword="null"/> is open.</summary>
	/// <param name="fromDate">The first local day, or <see langword="null"/> for the earliest.</param>
	/// <param name="toDate">The last local day, or <see langword="null"/> for the latest.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The number of rows written.</returns>
	Task<int> ReprocessAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken cancellationToken);
}
