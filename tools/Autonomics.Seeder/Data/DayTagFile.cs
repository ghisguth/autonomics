using System;

namespace Autonomics.Seeder.Data;

/// <summary>A day tags file (<c>settings/day_tags/&lt;date&gt;.json</c>).</summary>
/// <param name="Date">The day the tags belong to, from the file name.</param>
/// <param name="Path">The file.</param>
public sealed record DayTagFile(DateOnly Date, string Path);
