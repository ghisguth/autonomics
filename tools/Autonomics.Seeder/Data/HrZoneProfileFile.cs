using System;

namespace Autonomics.Seeder.Data;

/// <summary>An HR zone profile file (<c>settings/hr_zone_profiles/&lt;valid_from&gt;.json</c>).</summary>
/// <param name="ValidFrom">The first day the profile applies, from the file name.</param>
/// <param name="Path">The file.</param>
public sealed record HrZoneProfileFile(DateOnly ValidFrom, string Path);
