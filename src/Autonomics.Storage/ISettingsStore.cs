using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Storage;

/// <summary>Reads and writes the settings (<c>app_settings</c>) and the HR zone profile history (<c>hr_zone_profiles</c>).</summary>
public interface ISettingsStore
{
	/// <summary>Returns the effective settings: stored values, with the code default for every key that is missing.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The settings; <c>UpdatedAt</c> is null until the first replacement.</returns>
	Task<SettingsDto> GetAsync(CancellationToken cancellationToken);

	/// <summary>Replaces every section in full and stamps <c>updated_at</c>; the incoming <c>UpdatedAt</c> is ignored.</summary>
	/// <param name="settings">The new settings, already validated.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored settings.</returns>
	Task<SettingsDto> ReplaceAsync(SettingsDto settings, CancellationToken cancellationToken);

	/// <summary>Returns the HR zone profile history, newest <c>ValidFrom</c> first.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The profiles.</returns>
	Task<IReadOnlyList<HrZoneProfileDto>> GetHrZoneProfilesAsync(CancellationToken cancellationToken);

	/// <summary>Inserts a profile at a <c>ValidFrom</c> no profile has yet: before the oldest, between two, or after the newest.</summary>
	/// <param name="profile">The validated profile; its <c>Id</c> is ignored.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored profile, or <see langword="null"/> when a profile already has that <c>ValidFrom</c> (also when a concurrent insert wins the unique index).</returns>
	Task<HrZoneProfileDto?> AppendHrZoneProfileAsync(HrZoneProfileDto profile, CancellationToken cancellationToken);

	/// <summary>Replaces the values of the profile with the given <c>ValidFrom</c> in place; its <c>Id</c> and <c>ValidFrom</c> stay, so the activities that point at it keep their link.</summary>
	/// <param name="validFrom">The <c>ValidFrom</c> of the profile to replace.</param>
	/// <param name="profile">The validated replacement values; its <c>Id</c> and <c>ValidFrom</c> are ignored.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored profile, or <see langword="null"/> when no profile has that <c>ValidFrom</c>.</returns>
	Task<HrZoneProfileDto?> ReplaceHrZoneProfileAsync(DateOnly validFrom, HrZoneProfileDto profile, CancellationToken cancellationToken);

	/// <summary>
	/// Deletes the profile with the given <c>ValidFrom</c>, nulling the <c>ZoneProfileId</c> of the activities that referenced it in the same
	/// transaction, so the activities survive and a reprocess re-resolves their zones from the remaining profiles.
	/// </summary>
	/// <param name="validFrom">The <c>ValidFrom</c> of the profile to delete.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>Whether a profile with that <c>ValidFrom</c> existed.</returns>
	Task<bool> DeleteHrZoneProfileAsync(DateOnly validFrom, CancellationToken cancellationToken);
}
