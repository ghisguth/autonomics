using System.Collections.Generic;

namespace Autonomics.Models;

/// <summary>The run-classification settings (stored in <c>app_settings.run_classification</c>).</summary>
public sealed class RunClassificationSettings
{
	/// <summary>Gets the ordered rules; the first match wins.</summary>
	public IReadOnlyList<RunClassificationRule> Rules { get; init; } = [];
}
