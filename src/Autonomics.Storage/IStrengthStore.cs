using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Strength;

namespace Autonomics.Storage;

/// <summary>Reads the projected strength sessions (<c>activities</c> rows and their <c>strength_sets</c>) the progression report groups.</summary>
public interface IStrengthStore
{
	/// <summary>Returns the strength sessions of an inclusive range with all their exercise entries.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The sessions, oldest first.</returns>
	Task<IReadOnlyList<StrengthSessionFacts>> GetSessionsAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);
}
