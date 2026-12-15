using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>Reads and writes the user-entered day tags (<c>day_tags</c>); no projection or reprocess touches the table.</summary>
public interface IDayTagStore
{
	/// <summary>Returns the days of an inclusive range that have a tag, with the tags of each day in enum order.</summary>
	/// <param name="firstDay">The first day.</param>
	/// <param name="lastDay">The last day.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The tagged days, oldest first.</returns>
	Task<IReadOnlyList<DayTagsDto>> GetAsync(DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken);

	/// <summary>Replaces one day's tags in full: the day's rows are deleted and the distinct tags inserted, in one transaction; an empty set clears the day.</summary>
	/// <param name="day">The day.</param>
	/// <param name="tags">The new tags; duplicates collapse.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored set, in enum order.</returns>
	Task<DayTagsDto> ReplaceAsync(DateOnly day, IReadOnlyCollection<DayTag> tags, CancellationToken cancellationToken);
}
