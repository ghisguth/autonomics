namespace Autonomics.Seeder.Data;

/// <summary>A profile payload file.</summary>
/// <param name="Kind">The profile kind.</param>
/// <param name="Path">The file.</param>
public sealed record ProfileFile(string Kind, string Path);
