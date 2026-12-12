using System;
using System.Collections.Generic;

using Autonomics.Models;

namespace Autonomics.ReadModels;

/// <summary>Everything the Markdown export prints: the answers of the read routes for one range, as the routes return them.</summary>
/// <param name="From">The first local day.</param>
/// <param name="To">The last local day (inclusive).</param>
/// <param name="GeneratedAt">The instant the export was made.</param>
/// <param name="Today">The throttle of the current local day.</param>
/// <param name="ThrottleDays">The throttle of every day of the range (<c>GET /api/throttle/history</c>).</param>
/// <param name="Summary">The executive summary (<c>GET /api/summary</c>).</param>
/// <param name="Weekly">The weekly rollups (<c>GET /api/weekly</c>).</param>
/// <param name="Days">The stored wellness days with every metric (<c>days</c> of <c>GET /api/wellness</c>).</param>
/// <param name="Body">The scale and tape readings (<c>GET /api/body</c>).</param>
/// <param name="Runs">The like-for-like run comparisons (<c>GET /api/runs/comparisons</c>).</param>
/// <param name="Strength">The strength progression (<c>GET /api/strength</c>).</param>
/// <param name="Activities">Every activity of the range with its detail (<c>GET /api/activities</c>).</param>
public sealed record ExportData(
	DateOnly From,
	DateOnly To,
	DateTimeOffset GeneratedAt,
	ThrottleDayDto Today,
	IReadOnlyList<ThrottleDayDto> ThrottleDays,
	SummaryResponse Summary,
	WeeklyResponse Weekly,
	IReadOnlyList<DailyWellnessDto> Days,
	IReadOnlyList<BodyMeasurementDto> Body,
	RunComparisonsResponse Runs,
	StrengthResponse Strength,
	ActivitiesResponse Activities);
