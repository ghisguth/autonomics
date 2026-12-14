using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics;
using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>Reads the projected rows behind <c>GET /api/wellness</c> and <c>GET /api/body</c> (<c>daily_wellness</c>, <c>body_measurements</c>).</summary>
public interface IWellnessStore
{
	/// <summary>Returns the <c>daily_wellness</c> rows of an inclusive range with every value column.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The days that have a row, oldest first.</returns>
	Task<IReadOnlyList<DailyWellnessDto>> GetDaysAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);

	/// <summary>Returns every <c>daily_wellness</c> row with the columns the VO2 max trend reads.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The whole history, oldest first.</returns>
	Task<IReadOnlyList<Vo2Reading>> GetVo2HistoryAsync(CancellationToken cancellationToken);

	/// <summary>Returns the <c>body_measurements</c> rows of an inclusive range.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The readings by measurement time, kind and sequence.</returns>
	Task<IReadOnlyList<BodyMeasurementDto>> GetBodyAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);

	/// <summary>Returns the date of the most recent reading of one kind, whichever side of any range it falls on.</summary>
	/// <param name="kind">The reading kind.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The kind and its latest reading date, <see langword="null"/> when the kind has no reading at all.</returns>
	Task<BodyLastDto> GetBodyLastAsync(FitIndexKind kind, CancellationToken cancellationToken);
}
