using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The double-progression advisor's settings (docs/architecture/API.md §6): the rep range, and the optional load increment, of each configured exercise.</summary>
public sealed class StrengthSettings
{
	/// <summary>Gets the configured exercises; empty until the user adds one on <c>/settings</c>.</summary>
	public IReadOnlyList<StrengthExerciseSetting> Exercises { get; init; } = [];
}
