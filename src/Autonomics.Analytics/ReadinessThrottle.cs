using System;

using Autonomics.Models;

namespace Autonomics.Analytics;

/// <summary>
/// The Readiness Throttle calculator. Bootstrap stub: it applies only the data-sufficiency rule; until the
/// baseline-relative rules exist (task "Readiness Throttle engine", M1) every day is
/// <see cref="ThrottleCondition.Unknown"/>. The call shape is the contract the API and the tests build on.
/// </summary>
public sealed class ReadinessThrottle
{
	private readonly ThrottleSettings _settings;

	/// <summary>Initializes a new instance of the <see cref="ReadinessThrottle"/> class.</summary>
	/// <param name="settings">The throttle configuration.</param>
	public ReadinessThrottle(ThrottleSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);
		_settings = settings;
	}

	/// <summary>Returns whether a day has enough signals for a verdict.</summary>
	/// <param name="inputs">The day's signals.</param>
	/// <returns><see langword="true"/> when at least <see cref="ThrottleSettings.MinimumSignals"/> signals are present.</returns>
	public bool HasEnoughData(ThrottleInputs inputs)
	{
		ArgumentNullException.ThrowIfNull(inputs);
		var present = (inputs.HrvSevenDayAverageMs.HasValue ? 1 : 0)
			+ (inputs.SleepScoreThreeDayAverage.HasValue ? 1 : 0)
			+ (inputs.ReadinessThreeDayAverage.HasValue ? 1 : 0);
		return present >= _settings.MinimumSignals;
	}

	/// <summary>Evaluates one day.</summary>
	/// <param name="inputs">The day's signals.</param>
	/// <returns>The directive; <see cref="ThrottleCondition.Unknown"/> until the rules exist.</returns>
	public ThrottleCondition Evaluate(ThrottleInputs inputs)
	{
		if (!HasEnoughData(inputs))
		{
			return ThrottleCondition.Unknown;
		}

		// The baseline-relative rules (docs/architecture/ANALYTICS.md §8) land with the M1 engine task.
		return ThrottleCondition.Unknown;
	}
}
