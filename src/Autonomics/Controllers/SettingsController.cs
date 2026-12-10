using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;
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

	/// <summary>Initializes a new instance of the <see cref="SettingsController"/> class.</summary>
	/// <param name="store">The settings store, or <see langword="null"/> when no database is configured.</param>
	public SettingsController(ISettingsStore? store = null)
	{
		_store = store;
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

	/// <summary>Replaces the settings in full.</summary>
	/// <param name="settings">The new settings; <c>updatedAt</c> is ignored.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored settings, <c>400</c> when a rule is broken, or <c>503</c> without a database.</returns>
	[HttpPut]
	[ProducesResponseType<SettingsDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> PutAsync([FromBody] SettingsDto settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(settings);
		if (_store is null)
		{
			return NoDatabase();
		}

		var errors = SettingsValidator.Validate(settings);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		return Ok(await _store.ReplaceAsync(settings, cancellationToken).ConfigureAwait(false));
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

	/// <summary>Inserts a profile at a date no profile has: before the oldest, between two, or after the newest.</summary>
	/// <param name="request">The new profile; floors are derived from the method unless all five are given.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>201</c> with the stored profile, <c>400</c> when invalid, <c>409</c> when a profile has that <c>validFrom</c> already, or <c>503</c> without a database.</returns>
	[HttpPost("hr-zones")]
	[ProducesResponseType<HrZoneProfileDto>(StatusCodes.Status201Created)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status409Conflict)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> PostHrZoneAsync([FromBody] NewHrZoneProfile request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if (_store is null)
		{
			return NoDatabase();
		}

		var errors = SettingsValidator.Validate(request, out var floors);
		if (errors.Count > 0)
		{
			return ValidationProblem(new ValidationProblemDetails(errors));
		}

		var stored = await _store.AppendHrZoneProfileAsync(ToProfile(request, floors), cancellationToken).ConfigureAwait(false);
		return stored is null
			? Problem(title: "A profile with that validFrom exists; replace it with PUT /api/settings/hr-zones/{validFrom}.", statusCode: StatusCodes.Status409Conflict)
			: Created(new Uri(Request.PathBase + "/api/settings/hr-zones", UriKind.Relative), stored);
	}

	/// <summary>Replaces the profile that has the given <c>validFrom</c> in place, keeping its id.</summary>
	/// <param name="validFrom">The <c>validFrom</c> of the profile to replace, <c>yyyy-MM-dd</c>.</param>
	/// <param name="request">The replacement; its <c>validFrom</c> must equal the route's (a move is not a replace).</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>200</c> with the stored profile, <c>400</c> when invalid, <c>404</c> when no profile has that date, or <c>503</c> without a database.</returns>
	[HttpPut("hr-zones/{validFrom}")]
	[ProducesResponseType<HrZoneProfileDto>(StatusCodes.Status200OK)]
	[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> PutHrZoneAsync(string validFrom, [FromBody] NewHrZoneProfile request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if (_store is null)
		{
			return NoDatabase();
		}

		if (!DateOnly.TryParseExact(validFrom, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
		{
			return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]> { ["validFrom"] = ["Must be an ISO date (yyyy-MM-dd)."] }));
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
		return stored is null
			? Problem(title: $"No profile has validFrom {validFrom}.", statusCode: StatusCodes.Status404NotFound)
			: Ok(stored);
	}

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

	private ObjectResult NoDatabase() => Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
}
