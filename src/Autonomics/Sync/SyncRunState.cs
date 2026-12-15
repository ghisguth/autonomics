using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace Autonomics.Sync;

/// <summary>What one run did so far: the counts that go to <c>sync_runs.counts</c> (numbers only), the failures, and the days the projections must rebuild.</summary>
internal sealed class SyncRunState
{
	/// <summary>The most failed steps one run stores in <c>sync_runs.failed_steps</c>; <c>failures</c> still counts every one.</summary>
	public const int MaxStoredFailedSteps = 200;

	private readonly Dictionary<string, EndpointCounts> _daily = [];
	private readonly Dictionary<string, EndpointCounts> _profile = [];

	/// <summary>Gets or sets the Garmin requests sent, the opening one included.</summary>
	public int Requests { get; set; }

	public int Listed { get; set; }

	public int Added { get; set; }

	public int Updated { get; set; }

	public int NoFile { get; set; }

	public int ActivitiesFailed { get; set; }

	public List<SyncFailure> Failures { get; } = [];

	/// <summary>Gets or sets the failure that stopped the session (a rate limit, a block or a lost authorization), or <see langword="null"/>.</summary>
	public SyncFailure? Stop { get; set; }

	public DayRange DailyDays { get; } = new();

	/// <summary>Gets the days with at least one successful daily call (fetched, stored or empty, or no data); a planned day not in it is fetched again (`SyncService.ResumeFrom`).</summary>
	public HashSet<DateOnly> CoveredDays { get; } = [];

	/// <summary>Gets the days where an endpoint the daily projection reads failed with a 5xx or a transport error (docs/architecture/GARMIN.md §4).</summary>
	public HashSet<DateOnly> RetryDays { get; } = [];

	public DayRange ActivityDays { get; } = new();

	public int DailyStored => _daily.Values.Sum(c => c.Stored);

	public EndpointCounts Daily(string key) => Of(_daily, key);

	public EndpointCounts Profile(string kind) => Of(_profile, kind);

	/// <summary>Writes the counts as the JSON stored in <c>sync_runs.counts</c>.</summary>
	/// <returns>The JSON text.</returns>
	public string ToCountsJson() => new JsonObject
	{
		["requests"] = Requests,
		["daily"] = Section(_daily),
		["profile"] = Section(_profile),
		["activities"] = new JsonObject { ["listed"] = Listed, ["added"] = Added, ["updated"] = Updated, ["noFile"] = NoFile, ["failed"] = ActivitiesFailed },
	}.ToJsonString();

	/// <summary>Writes the first <see cref="MaxStoredFailedSteps"/> failures as the JSON stored in <c>sync_runs.failed_steps</c>: names, a day and an HTTP status, never a body, title or exception.</summary>
	/// <returns>The JSON text.</returns>
	public string ToFailedStepsJson()
	{
		var steps = new JsonArray();
		foreach (var failure in Failures.Take(MaxStoredFailedSteps))
		{
			int? status = failure.Detail is { Status: > 0 } detail ? detail.Status : null;
			steps.Add(new JsonObject
			{
				["endpoint"] = failure.Endpoint,
				["day"] = failure.Day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
				["kind"] = failure.Kind,
				["status"] = status,
			});
		}

		return steps.ToJsonString();
	}

	private static EndpointCounts Of(Dictionary<string, EndpointCounts> map, string key)
	{
		if (!map.TryGetValue(key, out var counts))
		{
			counts = new EndpointCounts();
			map[key] = counts;
		}

		return counts;
	}

	private static JsonObject Section(Dictionary<string, EndpointCounts> map)
	{
		var section = new JsonObject();
		foreach (var (key, counts) in map)
		{
			section[key] = new JsonObject { ["stored"] = counts.Stored, ["empty"] = counts.Empty, ["noData"] = counts.NoData, ["failed"] = counts.Failed };
		}

		return section;
	}
}
