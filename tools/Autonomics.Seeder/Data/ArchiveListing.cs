using System.Collections.Generic;

namespace Autonomics.Seeder.Data;

/// <summary>The validated file listing of an archive.</summary>
/// <param name="Daily">The daily payloads.</param>
/// <param name="Profiles">The profile payloads.</param>
/// <param name="Activities">The activities.</param>
/// <param name="FitIndex">The FitIndex exports.</param>
/// <param name="AppSettings">The <c>settings/app_settings.json</c> path, or <see langword="null"/> when the archive has none.</param>
/// <param name="HrZoneProfiles">The HR zone profiles, in date order.</param>
/// <param name="ActivityWorkoutOverrides">The workout-type overrides, in activity id order.</param>
/// <param name="DayTags">The day tag files, in date order.</param>
/// <param name="Zips">Every <c>garmin/activities/*.zip</c> path, with or without a summary and whatever its name (only <c>blobs-seed</c> reads them).</param>
/// <param name="Problems">The display paths of every file or directory with a name or header the layout does not know.</param>
public sealed record ArchiveListing(
	IReadOnlyList<DailyFile> Daily,
	IReadOnlyList<ProfileFile> Profiles,
	IReadOnlyList<ActivityFile> Activities,
	IReadOnlyList<FitIndexFile> FitIndex,
	string? AppSettings,
	IReadOnlyList<HrZoneProfileFile> HrZoneProfiles,
	IReadOnlyList<ActivityWorkoutOverrideFile> ActivityWorkoutOverrides,
	IReadOnlyList<DayTagFile> DayTags,
	IReadOnlyList<string> Zips,
	IReadOnlyList<string> Problems);
