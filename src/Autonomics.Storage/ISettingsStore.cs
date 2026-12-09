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

	/// <summary>Appends a profile when its <c>ValidFrom</c> is after the newest one's (history is never rewritten).</summary>
	/// <param name="profile">The validated profile; its <c>Id</c> is ignored.</param>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns>The stored profile, or <see langword="null"/> when its <c>ValidFrom</c> is not after the newest profile's.</returns>
	Task<HrZoneProfileDto?> AppendHrZoneProfileAsync(HrZoneProfileDto profile, CancellationToken cancellationToken);
}
