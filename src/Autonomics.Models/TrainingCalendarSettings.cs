using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The training block calendar settings (docs/architecture/API.md §6): the blocks, each with its own wave and re-test date.</summary>
public sealed class TrainingCalendarSettings
{
	/// <summary>Gets the configured blocks; empty until the user adds one on <c>/settings</c>. Blocks never overlap.</summary>
	public IReadOnlyList<TrainingBlockSetting> Blocks { get; init; } = [];
}
