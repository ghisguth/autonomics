namespace Autonomics.Seeder.Data;

/// <summary>An activity summary file and its FIT archive.</summary>
/// <param name="Id">The Garmin activity id, from the file name.</param>
/// <param name="MetaPath">The summary file.</param>
/// <param name="ZipPath">The FIT archive, or <see langword="null"/> when Garmin had none.</param>
public sealed record ActivityFile(long Id, string MetaPath, string? ZipPath);
