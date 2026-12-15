using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The body of <c>PUT /api/day-tags/{date}</c>: the day's new tag set, which replaces the old one in full.</summary>
public sealed class DayTagsRequest
{
	/// <summary>Gets the new tags; an absent property or a JSON null is <see langword="null"/> and the controller answers <c>400</c> with a <c>tags</c> error.</summary>
	public IReadOnlyList<DayTag>? Tags { get; init; }
}
