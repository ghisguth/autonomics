namespace Autonomics.Seeder.Data;

/// <summary>A FitIndex CSV export.</summary>
/// <param name="Kind"><see cref="ArchiveLayout.ScaleKind"/> or <see cref="ArchiveLayout.TapeKind"/>, from the header.</param>
/// <param name="Path">The file.</param>
public sealed record FitIndexFile(string Kind, string Path);
