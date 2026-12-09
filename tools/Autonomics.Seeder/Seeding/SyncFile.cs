namespace Autonomics.Seeder.Seeding;

/// <summary>One file a sync table wants in the archive.</summary>
/// <param name="Path">The target path.</param>
/// <param name="Bytes">The file's bytes.</param>
/// <param name="AlreadyHeld">Whether the archive already holds these bytes under another name, so nothing is written.</param>
internal sealed record SyncFile(string Path, byte[] Bytes, bool AlreadyHeld = false);
