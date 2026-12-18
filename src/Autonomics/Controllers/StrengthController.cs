using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Activities;
using Autonomics.Analytics.Strength;
using Autonomics.Garmin.Fit;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The strength progression of a date range (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/strength")]
public sealed class StrengthController : ControllerBase
{
	private readonly IStrengthStore? _store;
	private readonly ISettingsStore? _settings;
	private readonly IActivityStore? _activities;

	/// <summary>Initializes a new instance of the <see cref="StrengthController"/> class.</summary>
	/// <param name="store">The strength store, or <see langword="null"/> when no database is configured.</param>
	/// <param name="settings">The settings store that holds the weekly template and the advisor's rep ranges, or <see langword="null"/> when no database is configured.</param>
	/// <param name="activities">The activity store that holds the FIT zips, or <see langword="null"/> when no database is configured.</param>
	public StrengthController(IStrengthStore? store = null, ISettingsStore? settings = null, IActivityStore? activities = null)
	{
		_store = store;
		_settings = settings;
		_activities = activities;
	}

	/// <summary>Groups the strength sessions of an inclusive range by routine, with session tables and an exercise max-weight matrix.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The progression, <c>400</c> for a missing, bad, reversed or too long range, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<StrengthResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetAsync([FromQuery] string? from, [FromQuery] string? to, CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var errors = DateRange.TryParse(from, to, out var range);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var sessions = await _store.GetSessionsAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		var settings = _settings is null ? null : await _settings.GetAsync(cancellationToken).ConfigureAwait(false);
		var fitSets = await LatestFitSetsAsync(sessions, settings?.Strength, cancellationToken).ConfigureAwait(false);
		return Ok(StrengthProgression.Calculate(range.From, range.To, sessions, settings?.Targets, settings?.Strength, fitSets));
	}

	/// <summary>The FIT sets of the latest performed session of each configured exercise, deduplicated by activity; a missing or unreadable zip contributes nothing, so the advice degrades to null.</summary>
	private async Task<IReadOnlyDictionary<long, IReadOnlyList<FitSetFacts>>?> LatestFitSetsAsync(IReadOnlyList<StrengthSessionFacts> sessions, StrengthSettings? strength, CancellationToken cancellationToken)
	{
		if (_activities is null || strength is not { Exercises.Count: > 0 })
		{
			return null;
		}

		var wanted = new Dictionary<long, string>();
		foreach (var configured in strength.Exercises)
		{
			var name = configured.Exercise.Trim();
			var latest = sessions.LastOrDefault(s => s.FitSha256 is not null && s.Sets.Any(e => StrengthProgression.Matches(e.Exercise, name)));
			if (latest is { FitSha256: { } sha })
			{
				wanted[latest.ActivityId] = sha;
			}
		}

		Dictionary<long, IReadOnlyList<FitSetFacts>>? decoded = null;
		foreach (var (activityId, sha) in wanted)
		{
			IReadOnlyList<FitSetFacts>? sets = null;
			try
			{
				var zip = await _activities.GetFitZipAsync(activityId, sha, cancellationToken).ConfigureAwait(false);
				var extracted = zip is null ? null : FitStrengthSetExtractor.Extract(zip);
				sets = extracted?.Select(s => new FitSetFacts(s.Category, s.Exercise, s.Reps, s.WeightKg, s.DurationS)).ToList();
			}
			catch (FitDecodeException)
			{
				sets = null;
			}

			if (sets is not null)
			{
				decoded ??= [];
				decoded[activityId] = sets;
			}
		}

		return decoded;
	}
}
