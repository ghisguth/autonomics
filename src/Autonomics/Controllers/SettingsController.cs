using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
using Autonomics.Projections;
using Autonomics.Storage;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>The tunable settings and the HR zone profile history (docs/architecture/API.md §6).</summary>
[ApiController]
[Route("api/settings")]
public sealed class SettingsController : ControllerBase
{
	private readonly ISettingsStore? _store;
	private readonly ReprocessService? _reprocess;

	/// <summary>Initializes a new instance of the <see cref="SettingsController"/> class.</summary>
	/// <param name="store">The settings store, or <see langword="null"/> when no database is configured.</param>
	/// <param name="reprocess">The reprocess service, or <see langword="null"/> when no database is configured.</param>
	public SettingsController(ISettingsStore? store = null, ReprocessService? reprocess = null)
	{
		_store = store;
		_reprocess = reprocess;
	}

	/// <summary>Returns the effective settings.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The settings, or <c>503</c> without a database.</returns>
	[HttpGet]
	[ProducesResponseType<SettingsDto>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetAsync(CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return NoDatabase();
		}

		return Ok(await _store.GetAsync(cancellationToken).ConfigureAwait(false));
	}

	/// <summary>Replaces the settings in full, and reprocesses the activities when the run rules changed.</summary>
	/// <param name="settings">The new settings; <c>updatedAt</c> is ignored.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored settings, <c>400</c> when a rule is broken, <c>500</c> when the reprocess after the stored write cannot use a stored upload (the write stays stored), or <c>503</c> without a database.</returns>
	[HttpPut]
	[ProducesResponseType<SettingsDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> PutAsync([FromBody] SettingsDto settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(settings);
		if (_store is null || _reprocess is null)
		{
			return NoDatabase();
		}

		var errors = SettingsValidator.Validate(settings);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var previous = await _store.GetAsync(cancellationToken).ConfigureAwait(false);
		var stored = await _store.ReplaceAsync(settings, cancellationToken).ConfigureAwait(false);

		// Only the run classification changes what activities are projected: the rules and the cadence-lock thresholds; throttle and targets do not.
		if ((RulesDiffer(previous.RunClassification.Rules, stored.RunClassification.Rules)
				|| previous.RunClassification.CadenceLockHrBpm != stored.RunClassification.CadenceLockHrBpm
				|| previous.RunClassification.CadenceLockPaceSPerKm != stored.RunClassification.CadenceLockPaceSPerKm)
			&& await ReprocessActivitiesAsync(null, null, "Settings saved; the reprocess failed.") is { } failed)
		{
			return failed;
		}

		return Ok(stored);
	}

	/// <summary>Returns the HR zone profile history, newest first.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The profiles, or <c>503</c> without a database.</returns>
	[HttpGet("hr-zones")]
	[ProducesResponseType<IReadOnlyList<HrZoneProfileDto>>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> GetHrZonesAsync(CancellationToken cancellationToken)
	{
		if (_store is null)
		{
			return NoDatabase();
		}

		return Ok(await _store.GetHrZoneProfilesAsync(cancellationToken).ConfigureAwait(false));
	}

	/// <summary>Inserts a profile at a date no profile has: before the oldest, between two, or after the newest, and reprocesses the activities the profile covers.</summary>
	/// <param name="request">The new profile; floors are derived from the method unless all five are given.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>201</c> with the stored profile, <c>400</c> when invalid, <c>409</c> when a profile has that <c>validFrom</c> already, <c>500</c> when the reprocess after the stored write cannot use a stored upload (the write stays stored), or <c>503</c> without a database.</returns>
	[HttpPost("hr-zones")]
	[ProducesResponseType<HrZoneProfileDto>(StatusCodes.Status201Created)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status409Conflict)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> PostHrZoneAsync([FromBody] NewHrZoneProfile request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if (_store is null || _reprocess is null)
		{
			return NoDatabase();
		}

		var errors = SettingsValidator.Validate(request, out var floors);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var stored = await _store.AppendHrZoneProfileAsync(ToProfile(request, floors), cancellationToken).ConfigureAwait(false);
		if (stored is null)
		{
			return Problem(title: "A profile with that validFrom exists; replace it with PUT /api/settings/hr-zones/{validFrom}.", statusCode: StatusCodes.Status409Conflict);
		}

		if (await ReprocessWrittenProfileAsync(stored).ConfigureAwait(false) is { } failed)
		{
			return failed;
		}

		return Created(new Uri(Request.PathBase + "/api/settings/hr-zones", UriKind.Relative), stored);
	}

	/// <summary>Replaces the profile that has the given <c>validFrom</c> in place, keeping its id, and reprocesses the activities the profile covers.</summary>
	/// <param name="validFrom">The <c>validFrom</c> of the profile to replace, <c>yyyy-MM-dd</c>.</param>
	/// <param name="request">The replacement; its <c>validFrom</c> must equal the route's (a move is not a replace).</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>200</c> with the stored profile, <c>400</c> when invalid, <c>404</c> when no profile has that date, <c>500</c> when the reprocess after the stored write cannot use a stored upload (the write stays stored), or <c>503</c> without a database.</returns>
	[HttpPut("hr-zones/{validFrom}")]
	[ProducesResponseType<HrZoneProfileDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> PutHrZoneAsync(string validFrom, [FromBody] NewHrZoneProfile request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if (_store is null || _reprocess is null)
		{
			return NoDatabase();
		}

		if (TryParseRouteDate(validFrom, out var date) is { } problem)
		{
			return problem;
		}

		var errors = SettingsValidator.Validate(request, out var floors);
		if (errors.Count == 0 && request.ValidFrom != date)
		{
			errors["validFrom"] = ["Must equal the date in the route; a profile is replaced under its own validFrom, never moved."];
		}

		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var stored = await _store.ReplaceHrZoneProfileAsync(date, ToProfile(request, floors), cancellationToken).ConfigureAwait(false);
		if (stored is null)
		{
			return Problem(title: $"No profile has validFrom {validFrom}.", statusCode: StatusCodes.Status404NotFound);
		}

		if (await ReprocessWrittenProfileAsync(stored).ConfigureAwait(false) is { } failed)
		{
			return failed;
		}

		return Ok(stored);
	}

	/// <summary>Deletes the profile with the given <c>validFrom</c>, nulls the activities that pointed at it, and reprocesses the dates the profile covered.</summary>
	/// <param name="validFrom">The <c>validFrom</c> of the profile to delete, <c>yyyy-MM-dd</c>.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>204</c> when the profile was deleted, <c>400</c> when the route date is not an ISO date, <c>404</c> when no profile has that date, <c>500</c> when the reprocess after the delete cannot use a stored upload (the delete stays), or <c>503</c> without a database.</returns>
	[HttpDelete("hr-zones/{validFrom}")]
	[ProducesResponseType(StatusCodes.Status204NoContent)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> DeleteHrZoneAsync(string validFrom, CancellationToken cancellationToken)
	{
		if (_store is null || _reprocess is null)
		{
			return NoDatabase();
		}

		if (TryParseRouteDate(validFrom, out var date) is { } problem)
		{
			return problem;
		}

		if (!await _store.DeleteHrZoneProfileAsync(date, cancellationToken).ConfigureAwait(false))
		{
			return Problem(title: $"No profile has validFrom {validFrom}.", statusCode: StatusCodes.Status404NotFound);
		}

		// The deleted profile is gone from the list; the range it covered ends one day before the next newer profile, open when there is none.
		if (await ReprocessProfileRangeAsync(date, "Profile deleted; the reprocess failed.").ConfigureAwait(false) is { } failed)
		{
			return failed;
		}

		return NoContent();
	}

	/// <summary>Whether the two rule lists differ once serialized with the same options; the raw <c>jsonb</c> text is never compared, its key order is not stable.</summary>
	private static bool RulesDiffer(IReadOnlyList<RunClassificationRule> previous, IReadOnlyList<RunClassificationRule> stored) =>
		!string.Equals(JsonSerializer.Serialize(previous), JsonSerializer.Serialize(stored), StringComparison.Ordinal);

	private static HrZoneProfileDto ToProfile(NewHrZoneProfile request, int[] floors) => new()
	{
		Id = 0,
		ValidFrom = request.ValidFrom,
		Method = request.Method,
		MaxHrBpm = request.MaxHrBpm,
		RestingHrBpm = request.RestingHrBpm,
		Z1Floor = floors[0],
		Z2Floor = floors[1],
		Z3Floor = floors[2],
		Z4Floor = floors[3],
		Z5Floor = floors[4],
		Note = request.Note,
	};

	/// <summary>Parses the route's <c>validFrom</c> as an ISO date, or returns the 400 problem the PUT and the DELETE share; <paramref name="date"/> is default when it fails.</summary>
	private ActionResult? TryParseRouteDate(string validFrom, out DateOnly date)
	{
		if (DateOnly.TryParseExact(validFrom, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
		{
			return null;
		}

		date = default;
		return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["validFrom"] = ["Must be an ISO date (yyyy-MM-dd)."] }));
	}

	/// <summary>Reprocesses the activities over a range after a stored write; the write is committed, so the reprocess runs without the request token and a failure answers <c>500</c> without rolling the write back.</summary>
	private async Task<IActionResult?> ReprocessActivitiesAsync(DateOnly? from, DateOnly? to, string savedTitle)
	{
		try
		{
			// No request token: the write is committed, so the reprocess must finish even if the client disconnects (SyncService.TryProjectAsync).
			await _reprocess!.RunAsync(new ReprocessRequest { Scope = ReprocessScope.Activities, From = from, To = to }, CancellationToken.None).ConfigureAwait(false);
			return null;
		}
		catch (ProjectionIntegrityException ex)
		{
			// The message names the upload or activity id only, as ReprocessController.PostAsync does; the inner cause is deliberately not returned.
			return Problem(type: ReprocessController.IntegrityProblemType, title: savedTitle, detail: ex.Message, statusCode: StatusCodes.Status500InternalServerError);
		}
	}

	/// <summary>Reprocesses the dates the written profile covers: from its <c>ValidFrom</c> to the day before the next newer profile's, open when it is the newest (raw data ends today).</summary>
	private Task<IActionResult?> ReprocessWrittenProfileAsync(HrZoneProfileDto stored) =>
		ReprocessProfileRangeAsync(stored.ValidFrom, "Profile saved; the reprocess failed.");

	/// <summary>Reprocesses the range a profile covers: from its <c>validFrom</c> to the day before the next newer profile's, open when there is none (raw data ends today).</summary>
	private async Task<IActionResult?> ReprocessProfileRangeAsync(DateOnly validFrom, string savedTitle)
	{
		DateOnly? next = null;

		// No request token: the write is committed, so the range read must not be skipped by a client disconnect, exactly as the reprocess itself is not.
		foreach (var profile in await _store!.GetHrZoneProfilesAsync(CancellationToken.None).ConfigureAwait(false))
		{
			if (profile.ValidFrom > validFrom && (next is null || profile.ValidFrom < next.Value))
			{
				next = profile.ValidFrom;
			}
		}

		return await ReprocessActivitiesAsync(validFrom, next?.AddDays(-1), savedTitle).ConfigureAwait(false);
	}

	private ObjectResult NoDatabase() => Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
