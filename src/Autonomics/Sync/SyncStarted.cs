using System.Threading.Tasks;

using Autonomics.Models;

namespace Autonomics.Sync;

/// <summary>A run started in the background.</summary>
/// <param name="Run">The <c>running</c> row.</param>
/// <param name="Completion">Completes with the finished row; it never faults for a Garmin or projection error, only when the final write fails.</param>
public sealed record SyncStarted(SyncRunDto Run, Task<SyncRunDto> Completion) : SyncStart;
