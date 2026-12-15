using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Activities;
using Autonomics.Analytics.Rollups;
using Autonomics.Garmin.Fit;
using Autonomics.Models;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>Every activity of a date range with its detail (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/activities")]
public sealed class ActivitiesController : ControllerBase
{
	private readonly IActivityStore? _store;

	/// <summary>Initializes a new instance of the <see cref="ActivitiesController"/> class.</summary>
	/// <param name="store">The activity store, or <see langword="null"/> when no database is configured.</param>
	public ActivitiesController(IActivityStore? store = null)
	{
		_store = store;
	}

	/// <summary>Lists every projected activity (run, strength, swim, other) of an inclusive range, oldest first. No activity name is returned.</summary>
	/// <param name="from">The first local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="to">The last local day, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The activities, <c>400</c> for a missing, bad, reversed or too long range, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<ActivitiesResponse>(StatusCodes.Status200OK)]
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

		var activities = await _store.GetActivitiesAsync(range.From, range.To, cancellationToken).ConfigureAwait(false);
		return Ok(ActivityList.Calculate(range.From, range.To, activities));
	}

	/// <summary>One activity with its zones, the matched rule and, for a strength session, the working sets of its FIT file. Read-only; no activity name is returned.</summary>
	/// <param name="activityId">The Garmin activity id.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The detail, <c>404</c> without such an activity, <c>500</c> when a strength row's stored FIT file cannot be read, or <c>503</c> without a database.</returns>
	[HttpGet("{activityId:long}")]
	[ProducesResponseType<ActivityDetailDto>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType(StatusCodes.Status500InternalServerError)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetDetailAsync(long activityId, CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		var stored = await _store.GetActivityAsync(activityId, cancellationToken).ConfigureAwait(false);
		if (stored is null)
		{
			return Problem(title: $"No activity has id {activityId}.", statusCode: StatusCodes.Status404NotFound);
		}

		// Only a strength session reads its zip (decision B: the sets are decoded at read time, never projected).
		IReadOnlyList<FitSetFacts>? fitSets = null;
		if (ActivityKinds.Of(stored.Facts.TypeKey, stored.Facts.WorkoutType) == ActivityKind.Strength && stored.FitSha256 is { } sha256)
		{
			var zip = await _store.GetFitZipAsync(activityId, sha256, cancellationToken).ConfigureAwait(false);
			if (zip is null)
			{
				return UnreadableFit(activityId);
			}

			try
			{
				var sets = FitStrengthSetExtractor.Extract(zip);
				fitSets = sets is null ? null : [.. sets.Select(s => new FitSetFacts(s.Category, s.Exercise, s.Reps, s.WeightKg, s.DurationS))];
			}
			catch (FitDecodeException)
			{
				return UnreadableFit(activityId);
			}
		}

		var detail = ActivityDetail.Calculate(new ActivityDetailFacts { Facts = stored.Facts, WorkoutRule = stored.WorkoutRule, ZoneProfile = stored.ZoneProfile, FitSets = fitSets });
		return Ok(detail);
	}

	private ObjectResult UnreadableFit(long activityId) =>
		Problem(type: ReprocessController.IntegrityProblemType, title: $"The stored FIT file of activity {activityId} cannot be read.", statusCode: StatusCodes.Status500InternalServerError);
}
