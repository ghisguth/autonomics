using System;

namespace Autonomics.Models;

/// <summary>The body of <c>POST /api/reprocess</c>; every member is optional and an empty body or <c>{}</c> rebuilds everything.</summary>
public sealed class ReprocessRequest
{
	/// <summary>Gets the first local calendar day to rebuild, or <see langword="null"/> for the earliest raw day.</summary>
	public DateOnly? From { get; init; }

	/// <summary>Gets the last local calendar day to rebuild, or <see langword="null"/> for the latest raw day; it must not be before <see cref="From"/>.</summary>
	public DateOnly? To { get; init; }

	/// <summary>Gets the projection to rebuild, or <see langword="null"/> for every projection.</summary>
	public ReprocessScope? Scope { get; init; }
}
