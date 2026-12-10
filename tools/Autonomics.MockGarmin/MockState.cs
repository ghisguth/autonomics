using System.Collections.Concurrent;

namespace Autonomics.MockGarmin;

/// <summary>The accepted Bearer tokens (with an optional expiry) and the scripted failures of one app instance.</summary>
public sealed class MockState(TimeProvider time)
{
	private readonly ConcurrentDictionary<string, DateTimeOffset?> _tokens = new(StringComparer.Ordinal);
	private readonly Lock _scenarioLock = new();
	private readonly List<ScenarioState> _scenarios = [];

	public void AddToken(string token, DateTimeOffset? expiresAt = null) => _tokens[token] = expiresAt;

	public bool RemoveToken(string token) => _tokens.TryRemove(token, out _);

	public bool IsValid(string token) => _tokens.TryGetValue(token, out var expiresAt) && (expiresAt is null || expiresAt > time.GetUtcNow());

	public void AddScenario(Scenario scenario)
	{
		ArgumentNullException.ThrowIfNull(scenario);
		lock (_scenarioLock)
		{
			_scenarios.Add(new ScenarioState(scenario, scenario.Times));
		}
	}

	public void ClearScenarios()
	{
		lock (_scenarioLock)
		{
			_scenarios.Clear();
		}
	}

	/// <summary>The first scenario that still has uses and matches the path; consumes one use.</summary>
	public Scenario? TakeScenario(string path)
	{
		lock (_scenarioLock)
		{
			var state = _scenarios.Find(candidate => candidate.Remaining > 0 && path.StartsWith(candidate.Scenario.PathPrefix, StringComparison.Ordinal));
			if (state is null)
			{
				return null;
			}

			state.Remaining--;
			return state.Scenario;
		}
	}

	private sealed class ScenarioState(Scenario scenario, int remaining)
	{
		public Scenario Scenario { get; } = scenario;

		public int Remaining { get; set; } = remaining;
	}
}
