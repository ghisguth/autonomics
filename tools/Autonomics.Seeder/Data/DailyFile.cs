using System;

namespace Autonomics.Seeder.Data;

/// <summary>A daily payload file.</summary>
/// <param name="Endpoint">The Garmin endpoint.</param>
/// <param name="Date">The day.</param>
/// <param name="Path">The file.</param>
public sealed record DailyFile(string Endpoint, DateOnly Date, string Path);
